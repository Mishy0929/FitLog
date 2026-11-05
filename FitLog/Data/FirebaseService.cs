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

        public async Task<User> RegisterAsync(string fullName, string email, string password)
        {
            var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
            { Email = email, Password = password, DisplayName = fullName });
            var user = new User { Id = rec.Uid, FullName = fullName, Email = email, Role = "User" };
            await _db.Collection("Users").Document(rec.Uid).SetAsync(user);
            return user;
        }

        public async Task<User?> GetUserAsync(string uid)
        {
            var snap = await _db.Collection("Users").Document(uid).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<User>() : null;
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
                try
                {
                    await FirebaseAuth.DefaultInstance.GetUserByEmailAsync(email);
                    continue; // already exists
                }
                catch (FirebaseAuthException ex) when (ex.AuthErrorCode == AuthErrorCode.UserNotFound) { }

                var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
                { Email = email, Password = password, DisplayName = name });

                await _db.Collection("Users").Document(rec.Uid).SetAsync(
                    new User { Id = rec.Uid, FullName = name, Email = email, Role = role });
            }
        }

        // ---------- Workout logs ----------
        public async Task<List<WorkoutLog>> GetLogsAsync(string userId, string? exerciseId = null)
        {
            // Single-field filter + in-memory filter/sort avoids needing Firestore composite indexes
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
    }
}