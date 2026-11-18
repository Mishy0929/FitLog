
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

            var credential = CredentialFactory
                .FromFile<ServiceAccountCredential>(path)
                .ToGoogleCredential();

            if (FirebaseApp.DefaultInstance == null)
                FirebaseApp.Create(new AppOptions
                {
                    Credential = credential
                });

            _db = new FirestoreDbBuilder
            {
                ProjectId = config["Firebase:ProjectId"],
                GoogleCredential = credential
            }.Build();
        }

        // ---------- Auth ----------
        public async Task<string?> SignInAsync(string email, string password)
        {
            var body = JsonSerializer.Serialize(new
            {
                email,
                password,
                returnSecureToken = true
            });

            var res = await _http.PostAsync(
                $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={_apiKey}",
                new StringContent(body, Encoding.UTF8, "application/json"));

            if (!res.IsSuccessStatusCode)
                return null;

            using var doc = JsonDocument.Parse(
                await res.Content.ReadAsStringAsync());

            return doc.RootElement.GetProperty("localId").GetString();
        }

        public async Task<User> RegisterAsync(
            string fullName,
            string email,
            string password,
            string role)
        {
            var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(
                new UserRecordArgs
                {
                    Email = email,
                    Password = password,
                    DisplayName = fullName
                });

            var user = new User
            {
                Id = rec.Uid,
                FullName = fullName,
                Email = email,
                Role = role
            };

            await _db.Collection("Users")
                .Document(rec.Uid)
                .SetAsync(user);

            return user;
        }

        public async Task<User?> GetUserAsync(string uid)
        {
            var snap = await _db.Collection("Users")
                .Document(uid)
                .GetSnapshotAsync();

            return snap.Exists
                ? snap.ConvertTo<User>()
                : null;
        }

        public async Task<User?> GetUserByEmailAsync(string email)
        {
            var snap = await _db.Collection("Users")
                .WhereEqualTo("Email", email)
                .Limit(1)
                .GetSnapshotAsync();

            return snap.Count == 0
                ? null
                : snap.Documents[0].ConvertTo<User>();
        }

        // ---------- Exercises ----------
        public async Task<List<Exercise>> GetExercisesAsync()
        {
            var snap = await _db.Collection("Exercises")
                .GetSnapshotAsync();

            return snap.Documents
                .Where(d =>
                    !d.ContainsField("IsActive") ||
                    d.GetValue<bool>("IsActive"))
                .Select(d => d.ConvertTo<Exercise>())
                .OrderBy(e => e.Name)
                .ToList();
        }

        // READ: Get one active exercise.
        public async Task<Exercise?> GetExerciseAsync(string id)
        {
            var snap = await _db.Collection("Exercises")
                .Document(id)
                .GetSnapshotAsync();

            if (!snap.Exists)
                return null;

            if (snap.ContainsField("IsActive") &&
                !snap.GetValue<bool>("IsActive"))
                return null;

            return snap.ConvertTo<Exercise>();
        }

        // ---------- Seeding ----------
        public async Task SeedExercisesAsync()
        {
            var seed = new (string Name, string Category, string Unit, string Level, string Desc)[]
            {
        // Beginner
        ("Machine Chest Press", "Chest", "kg", "Beginner", "Guided chest press, a safe way to learn the movement."),
        ("Dumbbell Bench Press", "Chest", "kg", "Beginner", "Press dumbbells from a flat bench."),
        ("Lat Pulldown", "Back", "kg", "Beginner", "Pull the bar down to your upper chest."),
        ("Goblet Squat", "Legs", "kg", "Beginner", "Squat while holding one dumbbell at your chest."),
        ("Leg Press", "Legs", "kg", "Beginner", "Push the platform away on the leg press machine."),
        ("Dumbbell Shoulder Press", "Shoulders", "kg", "Beginner", "Press dumbbells overhead while seated."),
        ("Bicep Curl", "Arms", "kg", "Beginner", "Curl dumbbells up with controlled form."),
        ("Tricep Pushdown", "Arms", "kg", "Beginner", "Push the cable bar down to work the triceps."),
        // Intermediate
        ("Bench Press", "Chest", "kg", "Intermediate", "Barbell press from a flat bench."),
        ("Incline Dumbbell Press", "Chest", "kg", "Intermediate", "Press dumbbells on an incline bench."),
        ("Barbell Row", "Back", "kg", "Intermediate", "Row a barbell to your waist with a flat back."),
        ("Pull Up", "Back", "reps", "Intermediate", "Pull your chin over the bar."),
        ("Squat", "Legs", "kg", "Intermediate", "Barbell back squat."),
        ("Romanian Deadlift", "Legs", "kg", "Intermediate", "Hip hinge that targets hamstrings and glutes."),
        ("Overhead Press", "Shoulders", "kg", "Intermediate", "Standing barbell press overhead."),
        // Advanced
        ("Deadlift", "Back", "kg", "Advanced", "Lift a barbell from the floor to a standing position."),
        ("Front Squat", "Legs", "kg", "Advanced", "Squat with the barbell racked on the front of your shoulders."),
        ("Weighted Pull Up", "Back", "kg", "Advanced", "Pull ups with extra weight attached."),
        ("Power Clean", "Full Body", "kg", "Advanced", "Explosive lift from the floor to the shoulders."),
        ("Weighted Dip", "Chest", "kg", "Advanced", "Dips with extra weight on a belt.")
            };

            var col = _db.Collection("Exercises");
            var snap = await col.GetSnapshotAsync();
            var existing = new Dictionary<string, DocumentSnapshot>();
            foreach (var d in snap.Documents)
                if (d.ContainsField("Name")) existing.TryAdd(d.GetValue<string>("Name"), d);

            foreach (var s in seed)
            {
                if (existing.TryGetValue(s.Name, out var doc))
                {
                    // existing exercise: add or fix its level
                    if (!doc.ContainsField("Level") || doc.GetValue<string>("Level") != s.Level)
                        await col.Document(doc.Id).UpdateAsync(new Dictionary<string, object>
                { { "Level", s.Level }, { "Category", s.Category } });
                }
                else
                {
                    await col.AddAsync(new Exercise
                    { Name = s.Name, Category = s.Category, Unit = s.Unit, Level = s.Level, Description = s.Desc });
                }
            }
        }

        // ---------- SEEDING USERS ----------

        public async Task SeedUsersAsync()
        {
            var accounts = new[]
            {
                ("Test Client", "testclient@fitlog.com",
                    "FitLog123!", "User"),
                ("Test Trainer", "testtrainer@fitlog.com",
                    "FitLog123!", "Trainer")
            };

            foreach (var (name, email, password, role) in accounts)
            {
                UserRecord? existing = null;

                try
                {
                    existing = await FirebaseAuth.DefaultInstance
                        .GetUserByEmailAsync(email);
                }
                catch (FirebaseAuthException ex)
                    when (ex.AuthErrorCode == AuthErrorCode.UserNotFound)
                {
                }

                var uid = existing?.Uid;

                if (uid == null)
                {
                    var rec = await FirebaseAuth.DefaultInstance
                        .CreateUserAsync(new UserRecordArgs
                        {
                            Email = email,
                            Password = password,
                            DisplayName = name
                        });

                    uid = rec.Uid;
                }

                var docRef = _db.Collection("Users").Document(uid);
                var snap = await docRef.GetSnapshotAsync();

                if (snap.Exists)
                {
                    await docRef.UpdateAsync("Role", role);
                }
                else
                {
                    await docRef.SetAsync(new User
                    {
                        Id = uid,
                        FullName = name,
                        Email = email,
                        Role = role
                    });
                }
            }
        }

        // ---------- Workout logs ----------
        public async Task<List<WorkoutLog>> GetLogsAsync(string userId, string? exerciseId = null)
        {
            var snap = await _db.Collection("WorkoutLogs")
                .WhereEqualTo("UserId", userId)
                .GetSnapshotAsync();

            var logs = snap.Documents
                .Select(d => d.ConvertTo<WorkoutLog>());

            if (exerciseId != null)
                logs = logs.Where(l => l.ExerciseId == exerciseId);

            return logs.ToList();
        }

        public async Task<WorkoutLog?> GetLogAsync(string id)
        {
            var snap = await _db.Collection("WorkoutLogs")
                .Document(id)
                .GetSnapshotAsync();

            return snap.Exists
                ? snap.ConvertTo<WorkoutLog>()
                : null;
        }

        public Task AddLogAsync(WorkoutLog log)
        {
            return _db.Collection("WorkoutLogs").AddAsync(log);
        }

        public Task SaveLogAsync(WorkoutLog log)
        {
            return _db.Collection("WorkoutLogs")
                .Document(log.Id)
                .SetAsync(log);
        }

        // DELETE: Delete a workout log.
        public Task DeleteLogAsync(string id)
        {
            return _db.Collection("WorkoutLogs")
                .Document(id)
                .DeleteAsync();
        }

        // ---------- PERSONAL RECORDS ----------

        public async Task<List<PersonalRecord>> GetPRsAsync(string userId)
        {
            var snap = await _db.Collection("PersonalRecords")
                .WhereEqualTo("UserId", userId)
                .GetSnapshotAsync();

            return snap.Documents
                .Select(d => d.ConvertTo<PersonalRecord>())
                .ToList();
        }

        public async Task UpdatePRAsync(WorkoutLog log)
        {
            var prs = await GetPRsAsync(log.UserId);

            var pr = prs.FirstOrDefault(
                p => p.ExerciseId == log.ExerciseId);

            if (pr == null)
            {
                await _db.Collection("PersonalRecords").AddAsync(
                    new PersonalRecord
                    {
                        UserId = log.UserId,
                        ExerciseId = log.ExerciseId,
                        MaxWeight = log.Weight,
                        MaxReps = log.Reps,
                        DateAchieved = log.WorkoutDate
                    });
            }
            else if (log.Weight > pr.MaxWeight ||
                     (log.Weight == pr.MaxWeight &&
                      log.Reps > pr.MaxReps))
            {
                pr.MaxWeight = log.Weight;
                pr.MaxReps = log.Reps;
                pr.DateAchieved = log.WorkoutDate;

                await _db.Collection("PersonalRecords")
                    .Document(pr.Id)
                    .SetAsync(pr);
            }
        }

        // ---------- Trainer / client connections ----------
        public async Task<List<User>> GetTrainersAsync()
        {
            var snap = await _db.Collection("Users")
                .WhereEqualTo("Role", "Trainer")
                .GetSnapshotAsync();

            return snap.Documents
                .Select(d => d.ConvertTo<User>())
                .ToList();
        }

        public async Task<List<User>> GetClientsOfTrainerAsync(
            string trainerId)
        {
            var snap = await _db.Collection("Users")
                .WhereEqualTo("TrainerId", trainerId)
                .GetSnapshotAsync();

            return snap.Documents
                .Select(d => d.ConvertTo<User>())
                .ToList();
        }

        public async Task<List<TrainerRequest>> GetRequestsForAsync(
            string userId)
        {
            var col = _db.Collection("TrainerRequests");

            var asClient = await col
                .WhereEqualTo("ClientId", userId)
                .GetSnapshotAsync();

            var asTrainer = await col
                .WhereEqualTo("TrainerId", userId)
                .GetSnapshotAsync();

            var list = asClient.Documents
                .Concat(asTrainer.Documents)
                .Select(d => d.ConvertTo<TrainerRequest>())
                .ToList();

            foreach (var r in list)
            {
                r.Client = await GetUserAsync(r.ClientId);
                r.Trainer = await GetUserAsync(r.TrainerId);
            }

            return list
                .OrderByDescending(r => r.CreatedAt)
                .ToList();
        }

        public async Task<string?> CreateRequestAsync(
            string clientId,
            string trainerId,
            string initiatedBy)
        {
            var existing = await GetRequestsForAsync(clientId);

            if (existing.Any(r =>
                r.TrainerId == trainerId &&
                r.Status != "Declined"))
            {
                return "A request or connection with this person already exists.";
            }

            await _db.Collection("TrainerRequests").AddAsync(
                new TrainerRequest
                {
                    ClientId = clientId,
                    TrainerId = trainerId,
                    InitiatedBy = initiatedBy
                });

            return null;
        }

        public async Task<TrainerRequest?> GetRequestAsync(string id)
        {
            var snap = await _db.Collection("TrainerRequests")
                .Document(id)
                .GetSnapshotAsync();

            return snap.Exists
                ? snap.ConvertTo<TrainerRequest>()
                : null;
        }

        public async Task RespondToRequestAsync(
            TrainerRequest req,
            bool accept)
        {
            req.Status = accept ? "Accepted" : "Declined";

            await _db.Collection("TrainerRequests")
                .Document(req.Id)
                .SetAsync(req);

            if (accept)
            {
                await _db.Collection("Users")
                    .Document(req.ClientId)
                    .UpdateAsync("TrainerId", req.TrainerId);
        }

        // ---------- Profile (Update / Delete) ----------
        public async Task UpdateProfileAsync(string uid, Dictionary<string, object?> fields)
        {
            await _db.Collection("Users").Document(uid)
                .UpdateAsync(fields.ToDictionary(k => k.Key, k => k.Value!));

            if (fields.TryGetValue("FullName", out var name) && name is string n)
                await FirebaseAuth.DefaultInstance.UpdateUserAsync(new UserRecordArgs { Uid = uid, DisplayName = n });
        }

        public async Task DeleteAccountAsync(string uid)
        {
            var user = await GetUserAsync(uid);

            foreach (var coll in new[] { "WorkoutLogs", "PersonalRecords" })
            {
                var snap = await _db.Collection(coll).WhereEqualTo("UserId", uid).GetSnapshotAsync();
                foreach (var d in snap.Documents) await d.Reference.DeleteAsync();
            }

            foreach (var field in new[] { "ClientId", "TrainerId" })
            {
                var snap = await _db.Collection("TrainerRequests").WhereEqualTo(field, uid).GetSnapshotAsync();
                foreach (var d in snap.Documents) await d.Reference.DeleteAsync();
            }

            if (user?.Role == "Trainer")
            {
                var clients = await _db.Collection("Users").WhereEqualTo("TrainerId", uid).GetSnapshotAsync();
                foreach (var c in clients.Documents)
                    await c.Reference.UpdateAsync("TrainerId", null);
            }

            await _db.Collection("Users").Document(uid).DeleteAsync();
            await FirebaseAuth.DefaultInstance.DeleteUserAsync(uid);
        }
    }
}
