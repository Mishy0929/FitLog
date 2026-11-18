using FirebaseAdmin;
using FirebaseAdmin.Auth;
using FitLog.Models;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore;
using System.Text;
using System.Text.Json;

namespace FitLog.Data
{
    public class FirebaseService
    {
        private readonly FirestoreDb _db;
        private readonly string _apiKey;
        private static readonly HttpClient _http = new();

        public FirebaseService(IConfiguration config)
        {
            var path = config["Firebase:CredentialPath"]!;
            _apiKey = config["Firebase:WebApiKey"]!;

            var credential = CredentialFactory.FromFile<ServiceAccountCredential>(path).ToGoogleCredential();

            if (FirebaseApp.DefaultInstance == null)
                FirebaseApp.Create(new AppOptions { Credential = credential });

            _db = new FirestoreDbBuilder
            {
                ProjectId = config["Firebase:ProjectId"],
                GoogleCredential = credential
            }.Build();
        }

        // ---------- Auth ----------
        public async Task<string?> SignInAsync(string email, string password)
        {
            var body = JsonSerializer.Serialize(new { email, password, returnSecureToken = true });
            var res = await _http.PostAsync(
                $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={_apiKey}",
                new StringContent(body, Encoding.UTF8, "application/json"));
            if (!res.IsSuccessStatusCode) return null;
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            return doc.RootElement.GetProperty("localId").GetString();
        }

        public async Task<User> RegisterAsync(string fullName, string email, string password, string role)
        {
            var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
            { Email = email, Password = password, DisplayName = fullName });
            var user = new User { Id = rec.Uid, FullName = fullName, Email = email, Role = role };
            await _db.Collection("Users").Document(rec.Uid).SetAsync(user);
            return user;
        }

        public async Task<User?> GetUserAsync(string uid)
        {
            var snap = await _db.Collection("Users").Document(uid).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<User>() : null;
        }

        public async Task<User?> GetUserByEmailAsync(string email)
        {
            var snap = await _db.Collection("Users").WhereEqualTo("Email", email).Limit(1).GetSnapshotAsync();
            return snap.Count == 0 ? null : snap.Documents[0].ConvertTo<User>();
        }

        // ---------- Exercises ----------
        public async Task<List<Exercise>> GetExercisesAsync()
        {
            var snap = await _db.Collection("Exercises").GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<Exercise>()).ToList();
        }

        public async Task<Exercise?> GetExerciseAsync(string id)
        {
            var snap = await _db.Collection("Exercises").Document(id).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<Exercise>() : null;
        }

        // ---------- Seeding ----------
        public async Task SeedExercisesAsync()
        {
            var existing = await _db.Collection("Exercises").Limit(1).GetSnapshotAsync();
            if (existing.Count > 0) return;
            var seed = new (string, string, string)[]
            {
                ("Bench Press", "Chest", "kg"), ("Incline Dumbbell Press", "Chest", "kg"),
                ("Deadlift", "Back", "kg"), ("Barbell Row", "Back", "kg"), ("Pull Up", "Back", "reps"),
                ("Squat", "Legs", "kg"), ("Leg Press", "Legs", "kg"),
                ("Overhead Press", "Shoulders", "kg"), ("Bicep Curl", "Arms", "kg"), ("Tricep Pushdown", "Arms", "kg")
            };
            foreach (var (name, cat, unit) in seed)
                await _db.Collection("Exercises").AddAsync(new Exercise { Name = name, Category = cat, Unit = unit, Description = $"{name} exercise" });
        }

        public async Task SeedUsersAsync()
        {
            var accounts = new[]
            {
                ("Test Client",  "testclient@fitlog.com",  "FitLog123!", "User"),
                ("Test Trainer", "testtrainer@fitlog.com", "FitLog123!", "Trainer")
            };

            foreach (var (name, email, password, role) in accounts)
            {
                UserRecord? existing = null;
                try { existing = await FirebaseAuth.DefaultInstance.GetUserByEmailAsync(email); }
                catch (FirebaseAuthException ex) when (ex.AuthErrorCode == AuthErrorCode.UserNotFound) { }

                var uid = existing?.Uid;
                if (uid == null)
                {
                    var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
                    { Email = email, Password = password, DisplayName = name });
                    uid = rec.Uid;
                }

                var docRef = _db.Collection("Users").Document(uid);
                var snap = await docRef.GetSnapshotAsync();
                if (snap.Exists)
                    await docRef.UpdateAsync("Role", role);
                else
                    await docRef.SetAsync(new User { Id = uid, FullName = name, Email = email, Role = role });
            }
        }

        // ---------- Workout logs ----------
        public async Task<List<WorkoutLog>> GetLogsAsync(string userId, string? exerciseId = null)
        {
            var snap = await _db.Collection("WorkoutLogs").WhereEqualTo("UserId", userId).GetSnapshotAsync();
            var logs = snap.Documents.Select(d => d.ConvertTo<WorkoutLog>());
            if (exerciseId != null) logs = logs.Where(l => l.ExerciseId == exerciseId);
            return logs.ToList();
        }

        public async Task<WorkoutLog?> GetLogAsync(string id)
        {
            var snap = await _db.Collection("WorkoutLogs").Document(id).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<WorkoutLog>() : null;
        }

        public Task AddLogAsync(WorkoutLog log) => _db.Collection("WorkoutLogs").AddAsync(log);
        public Task SaveLogAsync(WorkoutLog log) => _db.Collection("WorkoutLogs").Document(log.Id).SetAsync(log);

        // ---------- Personal records ----------
        public async Task<List<PersonalRecord>> GetPRsAsync(string userId)
        {
            var snap = await _db.Collection("PersonalRecords").WhereEqualTo("UserId", userId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<PersonalRecord>()).ToList();
        }

        public async Task UpdatePRAsync(WorkoutLog log)
        {
            var prs = await GetPRsAsync(log.UserId);
            var pr = prs.FirstOrDefault(p => p.ExerciseId == log.ExerciseId);
            if (pr == null)
            {
                await _db.Collection("PersonalRecords").AddAsync(new PersonalRecord
                { UserId = log.UserId, ExerciseId = log.ExerciseId, MaxWeight = log.Weight, MaxReps = log.Reps, DateAchieved = log.WorkoutDate });
            }
            else if (log.Weight > pr.MaxWeight || (log.Weight == pr.MaxWeight && log.Reps > pr.MaxReps))
            {
                pr.MaxWeight = log.Weight; pr.MaxReps = log.Reps; pr.DateAchieved = log.WorkoutDate;
                await _db.Collection("PersonalRecords").Document(pr.Id).SetAsync(pr);
            }
        }

        // ---------- Trainer / client connections ----------
        public async Task<List<User>> GetTrainersAsync()
        {
            var snap = await _db.Collection("Users").WhereEqualTo("Role", "Trainer").GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<User>()).ToList();
        }

        public async Task<List<User>> GetClientsOfTrainerAsync(string trainerId)
        {
            var snap = await _db.Collection("Users").WhereEqualTo("TrainerId", trainerId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<User>()).ToList();
        }

        public async Task<List<TrainerRequest>> GetRequestsForAsync(string userId)
        {
            var col = _db.Collection("TrainerRequests");
            var asClient = await col.WhereEqualTo("ClientId", userId).GetSnapshotAsync();
            var asTrainer = await col.WhereEqualTo("TrainerId", userId).GetSnapshotAsync();
            var list = asClient.Documents.Concat(asTrainer.Documents)
                .Select(d => d.ConvertTo<TrainerRequest>()).ToList();
            foreach (var r in list)
            {
                r.Client = await GetUserAsync(r.ClientId);
                r.Trainer = await GetUserAsync(r.TrainerId);
            }
            return list.OrderByDescending(r => r.CreatedAt).ToList();
        }

        public async Task<string?> CreateRequestAsync(string clientId, string trainerId, string initiatedBy)
        {
            var existing = await GetRequestsForAsync(clientId);
            if (existing.Any(r => r.TrainerId == trainerId && r.Status != "Declined"))
                return "A request or connection with this person already exists.";

            await _db.Collection("TrainerRequests").AddAsync(new TrainerRequest
            { ClientId = clientId, TrainerId = trainerId, InitiatedBy = initiatedBy });
            return null;
        }

        public async Task<TrainerRequest?> GetRequestAsync(string id)
        {
            var snap = await _db.Collection("TrainerRequests").Document(id).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<TrainerRequest>() : null;
        }

        public async Task RespondToRequestAsync(TrainerRequest req, bool accept)
        {
            req.Status = accept ? "Accepted" : "Declined";
            await _db.Collection("TrainerRequests").Document(req.Id).SetAsync(req);
            if (accept)
                await _db.Collection("Users").Document(req.ClientId)
                    .UpdateAsync("TrainerId", req.TrainerId);
        }
    }
}