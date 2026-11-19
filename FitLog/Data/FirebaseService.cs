using FirebaseAdmin;
using FirebaseAdmin.Auth;
using FitLog.Models;
using FitLog.Services;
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

        // =====================================================================
        // Authentication (Firebase Auth stores salted password hashes)
        // =====================================================================
        public async Task<(string? Uid, string? Error)> SignInAsync(string email, string password)
        {
            var body = JsonSerializer.Serialize(new { email, password, returnSecureToken = true });
            var res = await _http.PostAsync(
                $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={_apiKey}",
                new StringContent(body, Encoding.UTF8, "application/json"));
            var text = await res.Content.ReadAsStringAsync();
            if (!res.IsSuccessStatusCode)
                return (null, text.Contains("USER_DISABLED") ? "disabled" : "invalid");

            using var doc = JsonDocument.Parse(text);
            return (doc.RootElement.GetProperty("localId").GetString(), null);
        }

        // Creates the Firebase account and the matching profile document.
        public async Task<User> CreateAccountAsync(string fullName, string email, string password, string role,
            string? trainerId = null, bool mustChangePassword = false, bool requestedTrainer = false)
        {
            var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
            { Email = email, Password = password, DisplayName = fullName });

            var user = new User
            {
                Id = rec.Uid,
                FullName = fullName,
                Email = email,
                Role = role,
                TrainerId = trainerId,
                MustChangePassword = mustChangePassword,
                RequestedTrainer = requestedTrainer
            };
            await SaveUserAsync(user);
            return user;
        }

        public Task SetPasswordAsync(string uid, string newPassword) =>
            FirebaseAuth.DefaultInstance.UpdateUserAsync(new UserRecordArgs { Uid = uid, Password = newPassword });

        public Task UpdateAuthProfileAsync(string uid, string name, string email) =>
            FirebaseAuth.DefaultInstance.UpdateUserAsync(new UserRecordArgs { Uid = uid, DisplayName = name, Email = email });

        public Task UpdateAuthNameAsync(string uid, string name) =>
            FirebaseAuth.DefaultInstance.UpdateUserAsync(new UserRecordArgs { Uid = uid, DisplayName = name });

        // Deactivated accounts cannot sign in but keep all data (BRU-8).
        public async Task SetActiveAsync(string uid, bool active)
        {
            await _db.Collection("Users").Document(uid).UpdateAsync("IsActive", active);
            await FirebaseAuth.DefaultInstance.UpdateUserAsync(new UserRecordArgs { Uid = uid, Disabled = !active });
        }

        // =====================================================================
        // Users and profiles
        // =====================================================================
        private static User ToUser(DocumentSnapshot d)
        {
            var u = d.ConvertTo<User>();
            if (u.Role == "User") u.Role = "Member";   // older accounts
            return u;
        }

        public async Task<User?> GetUserAsync(string uid)
        {
            var snap = await _db.Collection("Users").Document(uid).GetSnapshotAsync();
            return snap.Exists ? ToUser(snap) : null;
        }

        public async Task<User?> GetUserByEmailAsync(string email)
        {
            var snap = await _db.Collection("Users").WhereEqualTo("Email", email).Limit(1).GetSnapshotAsync();
            return snap.Count == 0 ? null : ToUser(snap.Documents[0]);
        }

        public Task SaveUserAsync(User user) => _db.Collection("Users").Document(user.Id).SetAsync(user);

        public async Task<User> RestoreProfileAsync(string uid, string fullName, string role, bool requestedTrainer)
        {
            var rec = await FirebaseAuth.DefaultInstance.GetUserAsync(uid);
            var user = new User { Id = uid, FullName = fullName, Email = rec.Email, Role = role, RequestedTrainer = requestedTrainer };
            await SaveUserAsync(user);
            return user;
        }

        public async Task<List<User>> GetUsersByRoleAsync(string role)
        {
            var snap = await _db.Collection("Users").WhereEqualTo("Role", role).GetSnapshotAsync();
            return snap.Documents.Select(ToUser).OrderBy(u => u.FullName).ToList();
        }

        public async Task<List<User>> GetTrainersAsync() =>
            (await GetUsersByRoleAsync("Trainer")).Where(u => u.IsActive).ToList();

        public async Task<List<User>> GetApplicantsAsync()
        {
            var snap = await _db.Collection("Users").WhereEqualTo("RequestedTrainer", true).GetSnapshotAsync();
            return snap.Documents.Select(ToUser).Where(u => u.Role == "Member").OrderBy(u => u.CreatedAt).ToList();
        }

        public async Task<List<User>> GetClientsOfTrainerAsync(string trainerId)
        {
            var snap = await _db.Collection("Users").WhereEqualTo("TrainerId", trainerId).GetSnapshotAsync();
            return snap.Documents.Select(ToUser).Where(u => u.Role == "Member").OrderBy(u => u.FullName).ToList();
        }

        // =====================================================================
        // Exercise library
        // =====================================================================
        public async Task<List<Exercise>> GetExercisesAsync(bool includeInactive = false)
        {
            var snap = await _db.Collection("Exercises").GetSnapshotAsync();
            var list = snap.Documents.Select(d => d.ConvertTo<Exercise>());
            if (!includeInactive) list = list.Where(e => e.IsActive);
            return list.OrderBy(e => e.Category).ThenBy(e => e.Name).ToList();
        }

        public async Task<Exercise?> GetExerciseAsync(string id)
        {
            var snap = await _db.Collection("Exercises").Document(id).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<Exercise>() : null;
        }

        public async Task SaveExerciseAsync(Exercise e)
        {
            if (string.IsNullOrEmpty(e.Id)) await _db.Collection("Exercises").AddAsync(e);
            else await _db.Collection("Exercises").Document(e.Id).SetAsync(e);
        }

        public async Task<bool> ExerciseNameExistsAsync(string name, string? exceptId)
        {
            var all = await GetExercisesAsync(includeInactive: true);
            return all.Any(e => e.Id != exceptId && e.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        }

        // =====================================================================
        // Workouts (one document holds the workout, its exercises and its sets)
        // =====================================================================
        public async Task<List<Workout>> GetWorkoutsAsync(string userId)
        {
            var snap = await _db.Collection("Workouts").WhereEqualTo("UserId", userId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<Workout>())
                .OrderByDescending(w => w.WorkoutDate).ThenByDescending(w => w.CreatedAt).ToList();
        }

        public async Task<Workout?> GetWorkoutAsync(string id)
        {
            var snap = await _db.Collection("Workouts").Document(id).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<Workout>() : null;
        }

        public async Task SaveWorkoutAsync(Workout w)
        {
            if (string.IsNullOrEmpty(w.Id))
            {
                var doc = await _db.Collection("Workouts").AddAsync(w);
                w.Id = doc.Id;
            }
            else
            {
                await _db.Collection("Workouts").Document(w.Id).SetAsync(w);
            }
        }

        public Task DeleteWorkoutAsync(string id) => _db.Collection("Workouts").Document(id).DeleteAsync();

        // =====================================================================
        // Personal records
        // =====================================================================
        public async Task<List<PersonalRecord>> GetPRsAsync(string userId)
        {
            var snap = await _db.Collection("PersonalRecords").WhereEqualTo("UserId", userId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<PersonalRecord>())
                .OrderBy(p => p.ExerciseName).ThenBy(p => p.RecordType).ToList();
        }

        // Replaces the stored PRs of one exercise with the recalculation from the remaining sets.
        public async Task<(List<PersonalRecord> Before, List<PersonalRecord> After)> RecalculateRecordsAsync(
            string userId, string exerciseId, string exerciseName, List<Workout> workouts)
        {
            var before = (await GetPRsAsync(userId)).Where(p => p.ExerciseId == exerciseId).ToList();
            var after = PersonalRecordService.Compute(userId, exerciseId, exerciseName, workouts);

            if (before.Count > 0 || after.Count > 0)
            {
                var batch = _db.StartBatch();
                foreach (var p in before) batch.Delete(_db.Collection("PersonalRecords").Document(p.Id));
                foreach (var p in after) batch.Create(_db.Collection("PersonalRecords").Document(), p);
                await batch.CommitAsync();
            }
            return (before, after);
        }

        // =====================================================================
        // Plans and assignments
        // =====================================================================
        public async Task<List<WorkoutPlan>> GetPlansByTrainerAsync(string trainerId)
        {
            var snap = await _db.Collection("WorkoutPlans").WhereEqualTo("TrainerId", trainerId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<WorkoutPlan>()).OrderByDescending(p => p.CreatedAt).ToList();
        }

        public async Task<WorkoutPlan?> GetPlanAsync(string id)
        {
            var snap = await _db.Collection("WorkoutPlans").Document(id).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<WorkoutPlan>() : null;
        }

        public async Task SavePlanAsync(WorkoutPlan p)
        {
            if (string.IsNullOrEmpty(p.Id))
            {
                var doc = await _db.Collection("WorkoutPlans").AddAsync(p);
                p.Id = doc.Id;
            }
            else
            {
                await _db.Collection("WorkoutPlans").Document(p.Id).SetAsync(p);
            }
        }

        public async Task DeletePlanAsync(string id)
        {
            foreach (var a in await GetAssignmentsForPlanAsync(id))
                await _db.Collection("PlanAssignments").Document(a.Id).DeleteAsync();
            await _db.Collection("WorkoutPlans").Document(id).DeleteAsync();
        }

        public async Task<List<PlanAssignment>> GetAssignmentsForPlanAsync(string planId)
        {
            var snap = await _db.Collection("PlanAssignments").WhereEqualTo("PlanId", planId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<PlanAssignment>()).ToList();
        }

        public async Task<List<PlanAssignment>> GetAssignmentsForClientAsync(string clientId)
        {
            var snap = await _db.Collection("PlanAssignments").WhereEqualTo("ClientId", clientId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<PlanAssignment>()).OrderByDescending(a => a.AssignedOn).ToList();
        }

        public async Task<PlanAssignment?> GetAssignmentAsync(string id)
        {
            var snap = await _db.Collection("PlanAssignments").Document(id).GetSnapshotAsync();
            return snap.Exists ? snap.ConvertTo<PlanAssignment>() : null;
        }

        // Returns how many clients were newly assigned (already-assigned clients are skipped).
        public async Task<int> AssignPlanAsync(WorkoutPlan plan, IEnumerable<string> clientIds)
        {
            var existing = (await GetAssignmentsForPlanAsync(plan.Id)).Select(a => a.ClientId).ToHashSet();
            int added = 0;
            foreach (var clientId in clientIds.Distinct())
            {
                if (existing.Contains(clientId)) continue;
                await _db.Collection("PlanAssignments").AddAsync(new PlanAssignment
                { PlanId = plan.Id, PlanName = plan.Name, TrainerId = plan.TrainerId, ClientId = clientId });
                added++;
            }
            return added;
        }

        public Task UnassignAsync(string assignmentId) => _db.Collection("PlanAssignments").Document(assignmentId).DeleteAsync();

        // =====================================================================
        // Trainer / client connection requests (optional way to link an existing member)
        // =====================================================================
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
                await _db.Collection("Users").Document(req.ClientId).UpdateAsync("TrainerId", req.TrainerId);
        }

        // =====================================================================
        // Seeding (starter exercises; test accounts only in Development)
        // =====================================================================
        public async Task SeedExercisesAsync()
        {
            var seed = new (string Name, string Category, string Unit, string Level, string Equipment, string Desc,
                        int Sets, int Min, int Max, int RestSec, string Tips)[]            {
                ("Machine Chest Press", "Chest", "kg", "Beginner", "Machine", "Guided chest press, a safe way to learn the movement.", 3, 10, 12, 60, "Keep your back flat against the pad and do not lock your elbows."),
                ("Dumbbell Bench Press", "Chest", "kg", "Beginner", "Dumbbells", "Press dumbbells from a flat bench.", 3, 8, 12, 90, "Lower the weights until your upper arms are level with the bench."),
                ("Lat Pulldown", "Back", "kg", "Beginner", "Cable machine", "Pull the bar down to your upper chest.", 3, 10, 12, 60, "Pull with your elbows, not your hands, and do not lean back too far."),
                ("Goblet Squat", "Legs", "kg", "Beginner", "Dumbbell", "Squat while holding one dumbbell at your chest.", 3, 10, 12, 60, "Keep your chest up and push your knees out over your toes."),
                ("Leg Press", "Legs", "kg", "Beginner", "Machine", "Push the platform away on the leg press machine.", 3, 10, 15, 90, "Do not let your lower back lift off the seat."),
                ("Dumbbell Shoulder Press", "Shoulders", "kg", "Beginner", "Dumbbells", "Press dumbbells overhead while seated.", 3, 8, 12, 60, "Brace your core and press straight up without arching your back."),
                ("Bicep Curl", "Arms", "kg", "Beginner", "Dumbbells", "Curl dumbbells up with controlled form.", 3, 10, 15, 45, "Keep your elbows by your sides and lower the weight slowly."),
                ("Tricep Pushdown", "Arms", "kg", "Beginner", "Cable machine", "Push the cable bar down to work the triceps.", 3, 10, 15, 45, "Keep your elbows pinned to your sides and fully straighten your arms."),
                ("Bench Press", "Chest", "kg", "Intermediate", "Barbell", "Barbell press from a flat bench.", 4, 6, 10, 120, "Pull your shoulder blades back and keep your feet flat on the floor."),
                ("Incline Dumbbell Press", "Chest", "kg", "Intermediate", "Dumbbells", "Press dumbbells on an incline bench.", 4, 8, 12, 90, "Use a 30 to 45 degree bench and keep your wrists over your elbows."),
                ("Barbell Row", "Back", "kg", "Intermediate", "Barbell", "Row a barbell to your waist with a flat back.", 4, 6, 10, 120, "Hinge at the hips, keep your back flat and pull to your lower ribs."),
                ("Pull Up", "Back", "reps", "Intermediate", "Pull-up bar", "Pull your chin over the bar.", 3, 5, 10, 90, "Start from a full hang. Use a resistance band if you cannot reach 5 reps."),
                ("Squat", "Legs", "kg", "Intermediate", "Barbell", "Barbell back squat.", 4, 5, 8, 150, "Keep your chest up and squat to at least parallel."),
                ("Romanian Deadlift", "Legs", "kg", "Intermediate", "Barbell", "Hip hinge that targets hamstrings and glutes.", 3, 8, 12, 120, "Push your hips back and keep the bar close to your legs."),
                ("Overhead Press", "Shoulders", "kg", "Intermediate", "Barbell", "Standing barbell press overhead.", 4, 5, 8, 120, "Squeeze your glutes and move your head through once the bar passes it."),
                ("Deadlift", "Back", "kg", "Advanced", "Barbell", "Lift a barbell from the floor to a standing position.", 4, 3, 6, 180, "Keep your back flat and push the floor away instead of pulling the bar."),
                ("Front Squat", "Legs", "kg", "Advanced", "Barbell", "Squat with the barbell racked on the front of your shoulders.", 4, 3, 6, 150, "Keep your elbows high and your torso upright."),
                ("Weighted Pull Up", "Back", "kg", "Advanced", "Pull-up bar and belt", "Pull ups with extra weight attached.", 4, 3, 6, 150, "Add weight in small steps and keep the full range of motion."),
                ("Power Clean", "Full Body", "kg", "Advanced", "Barbell", "Explosive lift from the floor to the shoulders.", 5, 2, 4, 180, "Start light and focus on speed under the bar. Ask a coach to check your form."),
                ("Weighted Dip", "Chest", "kg", "Advanced", "Dip bars and belt", "Dips with extra weight on a belt.", 4, 5, 8, 120, "Lean slightly forward and stop if your shoulders hurt.")
            };

            var col = _db.Collection("Exercises");
            var snap = await col.GetSnapshotAsync();

            var existing = new Dictionary<string, DocumentSnapshot>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in snap.Documents.Where(d => d.ContainsField("Name")))
                existing[d.GetValue<string>("Name")] = d;

            foreach (var s in seed)
            {
                if (existing.TryGetValue(s.Name, out var doc))
                {
                    // Add the recommendation to exercises that do not have one yet (never overwrite edits).
                    bool hasRecommendation = doc.ContainsField("RecommendedSets") && doc.GetValue<long>("RecommendedSets") > 0;
                    if (!hasRecommendation)
                        await doc.Reference.UpdateAsync(new Dictionary<string, object>
                        {
                            { "RecommendedSets", s.Sets }, { "RepsMin", s.Min }, { "RepsMax", s.Max },
                            { "RestSeconds", s.RestSec }, { "Tips", s.Tips }                        });
                    continue;
                }

                await col.AddAsync(new Exercise
                {
                    Name = s.Name,
                    Category = s.Category,
                    Unit = s.Unit,
                    Level = s.Level,
                    Equipment = s.Equipment,
                    Description = s.Desc,
                    IsActive = true,
                    RecommendedSets = s.Sets,
                    RepsMin = s.Min,
                    RepsMax = s.Max,
                    RestSeconds = s.RestSec,
                    Tips = s.Tips
                });
            }
        }

        public async Task SeedUsersAsync()
        {
            var accounts = new[]
            {
                ("Test Admin",   "admin@fitlog.com",       "FitLog123!", "Admin"),
                ("Test Trainer", "testtrainer@fitlog.com", "FitLog123!", "Trainer"),
                ("Test Client",  "testclient@fitlog.com",  "FitLog123!", "Member")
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
                    await docRef.UpdateAsync(new Dictionary<string, object> { { "Role", role }, { "IsActive", true } });
                else
                    await docRef.SetAsync(new User { Id = uid, FullName = name, Email = email, Role = role });
            }
        }
    }
}