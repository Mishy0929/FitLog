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

        public async Task SetActiveAsync(string uid, bool active)
        {
            await _db.Collection("Users").Document(uid).UpdateAsync("IsActive", active);
            await FirebaseAuth.DefaultInstance.UpdateUserAsync(new UserRecordArgs { Uid = uid, Disabled = !active });
        }


        private static User ToUser(DocumentSnapshot d)
        {
            var u = d.ConvertTo<User>();
            if (u.Role == "User") u.Role = "Member";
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


        public async Task<List<PersonalRecord>> GetPRsAsync(string userId)
        {
            var snap = await _db.Collection("PersonalRecords").WhereEqualTo("UserId", userId).GetSnapshotAsync();
            return snap.Documents.Select(d => d.ConvertTo<PersonalRecord>())
                .OrderBy(p => p.ExerciseName).ThenBy(p => p.RecordType).ToList();
        }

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

        // ---------- Exercise seed data ----------

        private static readonly Dictionary<string, string[]> SeedSteps =
            new(StringComparer.OrdinalIgnoreCase)
            {
                ["Machine Chest Press"] = new[]
            {
                "Adjust the seat so the handles are level with your mid-chest.",
                "Sit with your back flat against the pad and grip the handles.",
                "Press the handles forward until your arms are almost straight.",
                "Pause briefly, then return slowly to the start."
            },
                ["Dumbbell Bench Press"] = new[]
            {
                "Lie on a flat bench with a dumbbell in each hand at chest level.",
                "Plant your feet flat and pull your shoulder blades back.",
                "Press the dumbbells up until your arms are extended.",
                "Lower them slowly until your upper arms are level with the bench."
            },
                ["Lat Pulldown"] = new[]
            {
                "Sit down and secure your thighs under the pad.",
                "Grip the bar slightly wider than shoulder width.",
                "Pull the bar down to your upper chest, leading with your elbows.",
                "Return the bar slowly until your arms are fully extended."
            },
                ["Goblet Squat"] = new[]
            {
                "Hold one dumbbell vertically against your chest.",
                "Stand with your feet slightly wider than shoulder width.",
                "Lower into a squat, keeping your chest up and knees over your toes.",
                "Push through your heels to stand back up."
            },
                ["Leg Press"] = new[]
            {
                "Sit in the machine with your back and hips flat on the seat.",
                "Place your feet shoulder-width apart on the platform.",
                "Push the platform away until your legs are almost straight.",
                "Lower slowly until your knees reach about 90 degrees."
            },
                ["Dumbbell Shoulder Press"] = new[]
            {
                "Sit with your back supported and hold the dumbbells at shoulder height.",
                "Brace your core and keep your wrists above your elbows.",
                "Press the dumbbells straight up until your arms are extended.",
                "Lower them slowly back to shoulder height."
            },
                ["Bicep Curl"] = new[]
            {
                "Stand tall with a dumbbell in each hand, palms facing forward.",
                "Keep your elbows close to your sides.",
                "Curl the weights up toward your shoulders.",
                "Pause briefly at the top and squeeze your biceps.",
                "Lower the weights slowly back to the start."
            },
                ["Tricep Pushdown"] = new[]
            {
                "Stand facing the cable machine and grip the bar with your elbows at your sides.",
                "Push the bar down until your arms are fully straight.",
                "Squeeze your triceps at the bottom.",
                "Let the bar rise slowly until your forearms are just past parallel."
            },
                ["Bench Press"] = new[]
            {
                "Lie on the bench with your eyes under the bar and feet flat on the floor.",
                "Grip the bar slightly wider than shoulder width and pull your shoulder blades back.",
                "Unrack the bar and lower it to your mid-chest.",
                "Press the bar back up until your arms are extended."
            },
                ["Incline Dumbbell Press"] = new[]
            {
                "Set the bench to a 30 to 45 degree incline and sit back with the dumbbells on your thighs.",
                "Kick the weights up to chest level, palms facing forward.",
                "Press the dumbbells up and slightly together.",
                "Lower them slowly to the sides of your upper chest."
            },
                ["Barbell Row"] = new[]
            {
                "Hold the barbell and hinge at your hips with a flat back.",
                "Let the bar hang below your knees with your arms straight.",
                "Pull the bar to your lower ribs, squeezing your shoulder blades together.",
                "Lower the bar under control."
            },
                ["Pull Up"] = new[]
            {
                "Grip the bar slightly wider than shoulder width and hang fully.",
                "Pull your shoulder blades down, then pull your chest toward the bar.",
                "Get your chin over the bar.",
                "Lower yourself slowly to a full hang."
            },
                ["Squat"] = new[]
            {
                "Set the bar on your upper back and unrack it, then step back.",
                "Place your feet shoulder-width apart with toes slightly out.",
                "Lower by pushing your hips back and bending your knees to at least parallel.",
                "Drive through your heels to stand up."
            },
                ["Romanian Deadlift"] = new[]
            {
                "Hold the barbell at hip level with a shoulder-width grip.",
                "Soften your knees and push your hips back.",
                "Lower the bar along your legs until you feel a hamstring stretch.",
                "Drive your hips forward to stand tall."
            },
                ["Overhead Press"] = new[]
            {
                "Hold the bar at shoulder height with your grip just outside your shoulders.",
                "Squeeze your glutes and brace your core.",
                "Press the bar straight up, moving your head through once it passes.",
                "Lower the bar back to your shoulders under control."
            },
                ["Deadlift"] = new[]
            {
                "Stand with the bar over your mid-foot and grip it just outside your legs.",
                "Flatten your back and tighten your core.",
                "Push the floor away and stand up with the bar close to your legs.",
                "Lower the bar by pushing your hips back, then bending your knees."
            },
                ["Front Squat"] = new[]
            {
                "Rest the bar on the front of your shoulders with your elbows high.",
                "Stand with your feet shoulder-width apart.",
                "Lower straight down, keeping your torso upright.",
                "Drive up through your heels, keeping your elbows high."
            },
                ["Weighted Pull Up"] = new[]
            {
                "Attach the weight to a dip belt and grip the bar.",
                "Start from a full hang with your shoulders engaged.",
                "Pull until your chin is over the bar.",
                "Lower slowly to a full hang."
            },
                ["Power Clean"] = new[]
            {
                "Set up with the bar over your mid-foot and a flat back.",
                "Pull the bar off the floor and extend your hips explosively.",
                "Shrug and pull yourself under the bar, catching it on your shoulders.",
                "Stand up fully, then lower the bar under control."
            },
                ["Weighted Dip"] = new[]
            {
                "Attach the weight to a belt and support yourself on the dip bars.",
                "Lean slightly forward and lower until your upper arms are about parallel to the floor.",
                "Press back up until your arms are straight.",
                "Stop if you feel pain in your shoulders."
            }
            };

        public async Task SeedExercisesAsync()
        {
            var seed = new (string Name, string Category, string Unit, string Level, string Equipment, string Desc,
                        int Sets, int Min, int Max, int RestSec, string Tips)[]
            {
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
                    // Fill in the recommendation if sets OR reps are missing (fixes exercises showing 0 reps)
                    bool hasRecommendation =
                        doc.ContainsField("RecommendedSets") && doc.GetValue<long>("RecommendedSets") > 0 &&
                        doc.ContainsField("RepsMax") && doc.GetValue<long>("RepsMax") > 0;

                    if (!hasRecommendation)
                        await doc.Reference.UpdateAsync(new Dictionary<string, object>
                        {
                            { "RecommendedSets", s.Sets }, { "RepsMin", s.Min }, { "RepsMax", s.Max },
                            { "RestSeconds", s.RestSec }, { "Tips", s.Tips }
                        });

                    // Add steps to existing exercises that do not have any yet
                    if (SeedSteps.TryGetValue(s.Name, out var existingSteps) && !doc.ContainsField("Steps"))
                        await doc.Reference.UpdateAsync("Steps", existingSteps.ToList());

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
                    Tips = s.Tips,
                    Steps = SeedSteps.TryGetValue(s.Name, out var newSteps) ? newSteps.ToList() : new List<string>()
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