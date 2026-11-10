using FirebaseAdmin;
using FirebaseAdmin.Auth;
using FitLog.Models;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore;
using System.IO;
using System.Net.Http;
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
            var configuredPath = config["Firebase:CredentialPath"];
            var projectId = config["Firebase:ProjectId"];
            _apiKey = config["Firebase:WebApiKey"] ?? "";

            if (string.IsNullOrWhiteSpace(configuredPath))
                throw new InvalidOperationException(
                    "Firebase CredentialPath is missing.");

            if (string.IsNullOrWhiteSpace(projectId))
                throw new InvalidOperationException(
                    "Firebase ProjectId is missing.");

            if (string.IsNullOrWhiteSpace(_apiKey))
                throw new InvalidOperationException(
                    "Firebase WebApiKey is missing.");

            var path = Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(
                    Directory.GetCurrentDirectory(),
                    configuredPath);

            path = Path.GetFullPath(path);

            if (!File.Exists(path))
                throw new FileNotFoundException(
                    $"Firebase service account JSON was not found: {path}",
                    path);

            var credential = GoogleCredential.FromFile(path);

            if (FirebaseApp.DefaultInstance == null)
            {
                FirebaseApp.Create(new AppOptions
                {
                    Credential = credential,
                    ProjectId = projectId
                });
            }

            _db = new FirestoreDbBuilder
            {
                ProjectId = projectId,
                GoogleCredential = credential
            }.Build();
        }

        public async Task<string?> SignInAsync(
            string email, string password)
        {
            var body = JsonSerializer.Serialize(new
            {
                email,
                password,
                returnSecureToken = true
            });

            using var response = await _http.PostAsync(
                $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={_apiKey}",
                new StringContent(body, Encoding.UTF8, "application/json"));

            if (!response.IsSuccessStatusCode)
                return null;

            var content = await response.Content.ReadAsStringAsync();

            using var doc = JsonDocument.Parse(content);

            return doc.RootElement
                .GetProperty("localId")
                .GetString();
        }

        public async Task<User> RegisterAsync(string fullName, string email, string password)
        {
            var rec = await FirebaseAuth.DefaultInstance.CreateUserAsync(new UserRecordArgs
            { Email = email, Password = password, DisplayName = fullName });
            var user = new User { Id = rec.Uid, FullName = fullName, Email = email, Role = role };
            await _db.Collection("Users").Document(rec.Uid).SetAsync(user);
            return user;
        }

        public async Task<User?> GetUserAsync(string uid)
        {
            var snapshot = await _db.Collection("Users")
                .Document(uid)
                .GetSnapshotAsync();

            return snapshot.Exists
                ? snapshot.ConvertTo<User>()
                : null;
        }

        public async Task<List<Exercise>> GetExercisesAsync()
        {
            var snapshot = await _db.Collection("Exercises")
                .GetSnapshotAsync();

            return snapshot.Documents
                .Select(d => d.ConvertTo<Exercise>())
                .ToList();
        }
        public async Task<Exercise?> GetExerciseAsync(string id)
        {
            var snapshot = await _db.Collection("Exercises")
                .Document(id)
                .GetSnapshotAsync();

            return snapshot.Exists
                ? snapshot.ConvertTo<Exercise>()
                : null;
        }

        public async Task SeedExercisesAsync()
        {
            var collection = _db.Collection("Exercises");

            var exercises = new List<Exercise>
            {

                new Exercise
                {
                    Name = "Bench Press",
                    Category = "Chest",
                    Unit = "kg",

                    Description =
                        "The Bench Press is a fundamental compound upper-body exercise designed to develop chest strength, muscle size, and pressing power. It primarily targets the pectoral muscles while also engaging the front shoulders and triceps during the pressing movement. This exercise is commonly included in chest and upper-body training routines because it allows individuals to progressively increase resistance and build overall upper-body strength. Performing the movement with proper technique helps improve pushing performance, muscular coordination, and upper-body development.",

                    MuscleGroups =
                        "Pectorals, anterior deltoids, triceps",

                    RecommendedSets = 3,
                    RecommendedReps = "8-12",
                    RestSeconds = 120,

                    DifficultyLevel = "Intermediate",

                    Equipment =
                        "Barbell, weight plates, flat bench",

                    RecommendedWorkout =
                        "Include the Bench Press near the beginning of your chest or upper-body workout while your muscles are still relatively fresh. Perform 3 sets of 8-12 repetitions using a manageable weight. Pair it with Incline Dumbbell Press and other chest exercises to develop the upper and middle portions of the chest. Focus on controlled repetitions and gradually increase the resistance as your strength improves.",

                    Instructions =
                        "1. Lie flat on the bench with your eyes positioned underneath the bar and your feet firmly planted on the floor.\n" + 
                        "2. Grip the bar slightly wider than shoulder-width and keep your wrists straight.\n" +
                        "3. Position your shoulder blades back and down to create a stable upper-body position.\n" +
                        "4. Unrack the bar carefully and hold it directly above your chest with your arms extended.\n" +
                        "5. Slowly lower the bar toward your mid-chest while keeping your elbows at a comfortable angle.\n" +
                        "6. Once the bar reaches your chest area, press it upward in a controlled movement until your arms are extended.\n" +
                        "7. Repeat for the recommended repetitions and safely return the bar to the rack.",

                    Tips =
                        "Keep your feet planted and your shoulder blades stable throughout the movement. Avoid bouncing the bar off your chest. Use a spotter when attempting heavy weights, and prioritize proper technique over lifting heavier loads."
                },

                new Exercise
                {
                    Name = "Incline Dumbbell Press",
                    Category = "Chest",
                    Unit = "kg",

                    Description =
                        "The Incline Dumbbell Press is an upper-body pressing exercise that emphasizes the upper portion of the chest while also engaging the shoulders and triceps. Performing the movement on an inclined bench changes the pressing angle, allowing greater emphasis on the upper pectoral muscles compared with a traditional flat bench press. Using dumbbells also allows each arm to move independently, helping improve muscle coordination, stability, and balanced strength development. It is an effective exercise for individuals who want to build a fuller and stronger chest.",

                    MuscleGroups =
                        "Upper pectorals, anterior deltoids, triceps",

                    RecommendedSets = 3,
                    RecommendedReps = "10-12",
                    RestSeconds = 90,

                    DifficultyLevel = "Beginner",

                    Equipment =
                        "Incline bench, dumbbells",

                    RecommendedWorkout =
                        "Include the Incline Dumbbell Press in your chest workout after or alongside the Bench Press. Perform 3 sets of 10-12 repetitions using dumbbells that allow controlled movement. Combine it with flat pressing and chest isolation exercises for a more balanced chest routine. Gradually increase the dumbbell weight when you can complete all repetitions with proper form.",

                    Instructions =
                        "1. Adjust an incline bench to approximately 30-45 degrees and select a suitable pair of dumbbells. " + 
                        "2. Sit on the bench with a dumbbell resting on each thigh before carefully bringing them up to shoulder level. " +
                        "3. Keep your back supported, feet firmly planted, and core engaged. " +
                        "4. Position the dumbbells slightly outside your upper chest with your palms facing forward or slightly inward. " +
                        "5. Press both dumbbells upward until your arms are nearly extended without forcefully locking your elbows. " +
                        "6. Slowly lower the dumbbells back toward your upper chest while maintaining control. " +
                        "7. Repeat the movement for the recommended number of repetitions.",

                    Tips =
                        "Keep the bench at a moderate incline to avoid placing excessive emphasis on the shoulders. Maintain straight wrists and avoid allowing the dumbbells to collide at the top."
                },

                new Exercise
                {
                    Name = "Deadlift",
                    Category = "Back",
                    Unit = "kg",

                    Description =
                        "The Deadlift is a major compound strength exercise that develops the muscles responsible for lifting, stabilizing, and extending the body. It primarily targets the posterior chain, including the glutes, hamstrings, and lower-back muscles, while also engaging the core, traps, and grip. The exercise involves lifting a loaded barbell from the floor to a standing position using coordinated hip and knee extension. Regular practice with appropriate resistance can improve overall strength, lifting technique, and functional performance.",

                    MuscleGroups =
                        "Glutes, hamstrings, spinal erectors, trapezius, core",

                    RecommendedSets = 3,
                    RecommendedReps = "5-8",
                    RestSeconds = 180,

                    DifficultyLevel = "Advanced",

                    Equipment =
                        "Barbell, weight plates",

                    RecommendedWorkout =
                        "Perform the Deadlift as one of the primary strength exercises in your back or posterior-chain workout. Complete 3 sets of 5-8 repetitions with sufficient rest between sets. Because this movement requires considerable muscular effort, avoid performing it after exhausting your lower back with several demanding exercises. Use a manageable load and focus on consistent technique before increasing weight.",

                    Instructions =
                        "1. Stand with your feet approximately hip-width apart and position the barbell over the middle of your feet. " +
                        "2. Bend at your hips and knees to reach the bar, keeping your back in a neutral position. " +
                        "3. Grip the bar firmly with both hands just outside your legs. " +
                        "4. Engage your core, bring your chest into a stable position, and keep your shoulders slightly in front of the bar. " +
                        "5. Push through your feet and extend your hips and knees together to lift the bar from the floor. " +
                        "6. Stand upright without leaning backward or excessively extending your lower back. " +
                        "7. Push your hips backward and bend your knees to lower the bar carefully to the floor.",

                    Tips =
                        "Maintain a neutral spine and keep the bar close to your legs throughout the movement. Avoid rounding your back or jerking the weight off the floor. Begin with a light load and learn the movement before attempting heavier weights."
                },

                new Exercise
                {
                    Name = "Barbell Row",
                    Category = "Back",
                    Unit = "kg",

                    Description =
                        "The Barbell Row is a compound pulling exercise that strengthens the upper and middle back while developing overall pulling strength. It primarily targets the latissimus dorsi, rhomboids, and trapezius, with assistance from the biceps and rear shoulders. The exercise is performed by pulling a barbell toward the torso while maintaining a hinged position at the hips. It helps improve back thickness, upper-body stability, and muscular balance, making it a valuable addition to back-focused training routines.",

                    MuscleGroups =
                        "Latissimus dorsi, rhomboids, trapezius, biceps, rear deltoids",

                    RecommendedSets = 3,
                    RecommendedReps = "8-12",
                    RestSeconds = 90,

                    DifficultyLevel = "Intermediate",

                    Equipment =
                        "Barbell, weight plates",

                    RecommendedWorkout =
                        "Perform the Barbell Row during your back workout after or alongside other major pulling exercises. Complete 3 sets of 8-12 repetitions with controlled movement. It can be paired with Pull Ups and other back exercises to train different pulling patterns. Select a weight that allows you to maintain a stable torso throughout every repetition.",

                    Instructions =
                        "1. Stand with your feet approximately hip-width apart and position the barbell in front of your legs. " +
                        "2. Bend your knees slightly and hinge forward at the hips while maintaining a neutral spine. " +
                        "3. Grip the bar with both hands slightly wider than shoulder-width. " +
                        "4. Allow your arms to extend naturally while keeping your shoulders stable and your core engaged. " +
                        "5. Pull the bar toward your lower ribs or upper abdomen by driving your elbows backward. " +
                        "6. Briefly squeeze your back muscles at the top of the movement without raising your torso. " +
                        "7. Lower the bar slowly until your arms are extended, then repeat.",

                    Tips =
                        "Avoid rounding your lower back or using excessive body momentum to lift the bar. Keep your torso stable and focus on pulling with your back muscles rather than relying entirely on your arms."
                },

                new Exercise
                {
                    Name = "Pull Up",
                    Category = "Back",
                    Unit = "reps",

                    Description =
                        "The Pull Up is a bodyweight compound exercise that develops upper-body pulling strength, particularly in the back and arms. It primarily targets the latissimus dorsi while engaging the biceps, rhomboids, and supporting shoulder muscles. The exercise requires lifting your body toward a fixed overhead bar using controlled upper-body strength. Pull Ups are effective for improving relative strength, grip endurance, and back development. Beginners can use resistance bands or an assisted pull-up machine to gradually build the strength needed to perform unassisted repetitions.",

                    MuscleGroups =
                        "Latissimus dorsi, biceps, rhomboids, trapezius",

                    RecommendedSets = 3,
                    RecommendedReps = "5-10",
                    RestSeconds = 120,

                    DifficultyLevel = "Intermediate",

                    Equipment =
                        "Pull-up bar or assisted pull-up machine",

                    RecommendedWorkout =
                        "Include Pull Ups in your back workout as a primary bodyweight pulling movement. Perform 3 sets of 5-10 repetitions, adjusting the difficulty with assistance when necessary. Pair them with Barbell Rows or other back exercises to develop a balanced pulling routine. Beginners should focus on gradually increasing their controlled repetitions rather than forcing incomplete movements.",

                    Instructions =
                        "1. Stand underneath a pull-up bar and reach upward to grip it with both hands slightly wider than shoulder-width. " +
                        "2. Hang with your arms extended and your shoulders engaged rather than completely relaxed. " +
                        "3. Brace your core and keep your legs steady to prevent unnecessary swinging. " +
                        "4. Pull your body upward by driving your elbows down toward your sides. " +
                        "5. Continue until your chin reaches approximately bar height without excessively stretching your neck. " +
                        "6. Slowly lower your body until your arms return to the starting position. " +
                        "7. Repeat for the recommended repetitions, using assistance if needed.",

                    Tips =
                        "Avoid swinging your legs or using momentum to complete repetitions. If a full Pull Up is too difficult, use an assisted machine or resistance band while developing your strength."
                },

                new Exercise
                {
                    Name = "Squat",
                    Category = "Legs",
                    Unit = "kg",

                    Description =
                        "The Squat is a fundamental lower-body compound exercise that develops leg strength, muscular endurance, balance, and overall movement control. It primarily targets the quadriceps and glutes while also engaging the hamstrings and core muscles to stabilize the body. The movement involves bending the hips and knees to lower the body before returning to a standing position. Squats are widely used in strength and fitness programs because they develop functional lower-body strength and can be performed using bodyweight, dumbbells, or a barbell depending on an individual's ability and training experience.",

                    MuscleGroups =
                        "Quadriceps, glutes, hamstrings, core",

                    RecommendedSets = 3,
                    RecommendedReps = "10-12",
                    RestSeconds = 120,

                    DifficultyLevel = "Beginner",

                    Equipment =
                        "Bodyweight or barbell, weight plates, squat rack",

                    RecommendedWorkout =
                        "Perform Squats as one of the main exercises in your lower-body workout. Complete 3 sets of 10-12 repetitions using bodyweight or an appropriate external load. Combine them with exercises such as Leg Press and other lower-body movements for a complete leg routine. Beginners should first develop proper squat technique before progressing to heavier resistance.",

                    Instructions =
                        "1. Stand with your feet approximately shoulder-width apart and position your toes slightly outward if comfortable. " +
                        "2. Keep your chest lifted, shoulders relaxed, and core engaged. " +
                        "3. Begin the movement by bending your hips and knees while allowing your hips to move backward. " +
                        "4. Lower your body to a comfortable depth while keeping your heels planted on the floor. " +
                        "5. Make sure your knees generally follow the direction of your toes throughout the movement. " +
                        "6. Push through your feet to return to a standing position while maintaining control. " +
                        "7. Repeat for the recommended number of repetitions.",

                    Tips =
                        "Keep your heels on the floor and avoid allowing your knees to collapse inward. Start with bodyweight squats and increase resistance gradually as your technique and strength improve."
                },

                new Exercise
                {
                    Name = "Leg Press",
                    Category = "Legs",
                    Unit = "kg",

                    Description =
                        "The Leg Press is a machine-based lower-body exercise designed to strengthen the quadriceps, glutes, and supporting leg muscles. It allows individuals to perform a loaded pressing movement while their back remains supported against the machine. Because the machine provides stability, it can be useful for beginners learning to train their legs with external resistance. The Leg Press helps develop lower-body strength and muscular endurance and is commonly used alongside free-weight exercises in a balanced leg workout.",

                    MuscleGroups =
                        "Quadriceps, glutes, hamstrings",

                    RecommendedSets = 3,
                    RecommendedReps = "10-15",
                    RestSeconds = 90,

                    DifficultyLevel = "Beginner",

                    Equipment =
                        "Leg press machine",

                    RecommendedWorkout =
                        "Include the Leg Press in your lower-body workout after or alongside compound movements such as Squats. Perform 3 sets of 10-15 repetitions with a weight that allows a controlled range of motion. Combine it with other leg exercises to develop the quadriceps and glutes. Adjust the machine settings to ensure that your hips and lower back remain supported throughout the movement.",

                    Instructions =
                        "1. Sit on the leg press machine and position your back and hips securely against the padded support. " +
                        "2. Place your feet approximately shoulder-width apart on the platform. " +
                        "3. Grip the machine handles and extend your legs to release the safety mechanism according to the machine's design. " +
                        "4. Slowly bend your knees and lower the platform toward your body. " +
                        "5. Stop when you reach a comfortable depth without allowing your lower back or hips to lift from the seat. " +
                        "6. Push through your feet to extend your legs and move the platform away from your body. " +
                        "7. Avoid forcefully locking your knees, then repeat for the recommended repetitions.",

                    Tips =
                        "Keep your hips and lower back supported throughout the exercise. Avoid lowering the platform beyond a comfortable range of motion or locking your knees forcefully at the top."
                },

                new Exercise
                {
                    Name = "Overhead Press",
                    Category = "Shoulders",
                    Unit = "kg",

                    Description =
                        "The Overhead Press is a compound upper-body exercise that develops shoulder strength, pressing power, and upper-body stability. It primarily targets the deltoid muscles while also engaging the triceps and upper trapezius to assist with lifting the weight overhead. The exercise can be performed using a barbell or dumbbells while standing or seated. Regular training can improve shoulder strength and contribute to better performance in other upper-body pushing exercises. Proper positioning and controlled movement are important for maintaining shoulder and lower-back stability.",

                    MuscleGroups =
                        "Deltoids, triceps, upper trapezius, core",

                    RecommendedSets = 3,
                    RecommendedReps = "8-10",
                    RestSeconds = 90,

                    DifficultyLevel = "Intermediate",

                    Equipment =
                        "Barbell or dumbbells",

                    RecommendedWorkout =
                        "Perform the Overhead Press during your shoulder or upper-body workout. Complete 3 sets of 8-10 repetitions with a manageable weight. It can be combined with lateral raises and rear-delt exercises to develop the different portions of the shoulders. Keep your core engaged and avoid excessive lower-back arching while pressing.",

                    Instructions =
                        "1. Stand with your feet approximately shoulder-width apart or sit on a stable bench with back support. " +
                        "2. Hold a barbell or dumbbells at shoulder height with your wrists positioned securely above your elbows. " +
                        "3. Engage your core and keep your chest upright without excessively arching your lower back. " +
                        "4. Press the weight upward in a controlled movement until your arms are nearly extended overhead. " +
                        "5. Keep your head in a neutral position and allow the weight to move into a comfortable overhead position. " +
                        "6. Slowly lower the weight back to shoulder height while maintaining control. " +
                        "7. Repeat for the recommended number of repetitions.",

                    Tips =
                        "Use a manageable weight and keep your core engaged throughout the movement. Avoid leaning backward to complete repetitions, as this can place unnecessary stress on your lower back."
                },

                new Exercise
                {
                    Name = "Bicep Curl",
                    Category = "Arms",
                    Unit = "kg",

                    Description =
                        "The Bicep Curl is an isolation exercise designed to strengthen and develop the muscles located at the front of the upper arms. It primarily targets the biceps brachii while also involving the brachialis and forearm muscles during elbow flexion. The exercise is commonly performed using dumbbells, allowing each arm to work independently and helping improve balanced arm development. Regularly incorporating Bicep Curls into an arm workout can improve elbow-flexion strength, muscular endurance, and overall upper-arm appearance.",

                    MuscleGroups =
                        "Biceps brachii, brachialis, brachioradialis",

                    RecommendedSets = 3,
                    RecommendedReps = "10-15",
                    RestSeconds = 60,

                    DifficultyLevel = "Beginner",

                    Equipment =
                        "Dumbbells",

                    RecommendedWorkout =
                        "Include Bicep Curls in your dedicated arm workout or upper-body pulling routine. Perform 3 sets of 10-15 repetitions while maintaining controlled movement. Pair them with Hammer Curls and back exercises to develop the biceps and supporting arm muscles. Use a weight that allows you to complete every repetition without swinging your torso.",

                    Instructions =
                        "1. Stand upright with your feet approximately shoulder-width apart while holding a dumbbell in each hand. " +
                        "2. Allow your arms to hang naturally beside your body with your palms facing forward or slightly inward. " +
                        "3. Keep your elbows close to your sides and engage your core to maintain a stable posture. " +
                        "4. Slowly bend your elbows and curl the dumbbells toward your shoulders without moving your upper arms excessively. " +
                        "5. Briefly squeeze your biceps near the top of the movement. " +
                        "6. Gradually lower the dumbbells back to the starting position while resisting the weight. " +
                        "7. Repeat for the recommended number of repetitions.",

                    Tips =
                        "Keep your elbows close to your body and avoid swinging your torso. Focus on controlling the lowering portion of each repetition to maintain consistent muscle engagement."
                },

                new Exercise
                {
                    Name = "Tricep Pushdown",
                    Category = "Arms",
                    Unit = "kg",

                    Description =
                        "The Tricep Pushdown is an isolation exercise designed to strengthen and develop the triceps muscles located at the back of the upper arms. It is performed using a cable machine by pushing an attachment downward against resistance while keeping the elbows close to the body. The movement primarily targets the triceps brachii, which is responsible for extending the elbow and assisting in many upper-body pushing movements. Because the cable provides consistent resistance throughout the exercise, it allows individuals to focus on controlled muscle contractions and improve arm strength, muscular endurance, and overall triceps development. It is suitable for beginners and experienced individuals because the resistance can be adjusted according to their strength and training goals.",

                    MuscleGroups =
                        "Triceps brachii",

                    RecommendedSets = 3,
                    RecommendedReps = "10-15",
                    RestSeconds = 60,

                    DifficultyLevel = "Beginner",

                    Equipment =
                        "Cable machine, rope or straight-bar attachment",

                    RecommendedWorkout =
                        "Include the Tricep Pushdown in your dedicated arm workout or upper-body pushing routine. Perform 3 sets of 10-15 repetitions using a manageable weight that allows you to maintain proper form. It works particularly well after compound exercises such as Bench Press and Overhead Press. Pair it with Overhead Tricep Extensions to train the triceps through a different arm position. Focus on controlled repetitions and gradually increase resistance as your strength improves.",

                    Instructions =
                        "1. Stand upright in front of a cable machine with your feet approximately shoulder-width apart. Attach a straight bar or rope attachment to the high pulley and select an appropriate weight. " +
                        "2. Hold the attachment with both hands and position your elbows close to your sides, keeping them bent at approximately 90 degrees. " +
                        "3. Engage your core, maintain a straight back, and keep your shoulders relaxed. " +
                        "4. Push the attachment downward by extending your elbows until your arms are nearly straight. Keep your upper arms stationary throughout the movement. " +
                        "5. Briefly hold the bottom position and squeeze your triceps without forcefully locking your elbows. " +
                        "6. Slowly allow the attachment to return to the starting position while controlling the cable resistance. " +
                        "7. Repeat the movement for 10-15 repetitions while maintaining proper posture and controlled technique.",

                    Tips =
                        "Keep your elbows tucked close to your body and avoid swinging your upper torso to move the weight. Focus on contracting the triceps rather than simply pushing the attachment downward. Choose a resistance that allows you to complete every repetition with proper form."
                }
            };

            var existingSnapshot = await collection.GetSnapshotAsync();

            var existingByName = existingSnapshot.Documents
                .Where(d => d.ContainsField("Name"))
                .ToDictionary(
                    d => d.GetValue<string>("Name"),
                    d => d.Reference,
                    StringComparer.OrdinalIgnoreCase);

            foreach (var exercise in exercises)
            {
                exercise.CreatedAt = DateTime.UtcNow;

                if (existingByName.TryGetValue(
                    exercise.Name, out var document))
                {
                    await document.SetAsync(exercise);
                }
                else
                {
                    await collection.AddAsync(exercise);
                }
            }
        }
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
                UserRecord record;

                try
                {
                    record = await FirebaseAuth.DefaultInstance
                        .GetUserByEmailAsync(email);
                }
                catch (FirebaseAuthException ex)
                    when (ex.AuthErrorCode == AuthErrorCode.UserNotFound)
                {
                    record = await FirebaseAuth.DefaultInstance
                        .CreateUserAsync(new UserRecordArgs
                        {
                            Email = email,
                            Password = password,
                            DisplayName = name
                        });
                }

                var user = new User
                {
                    Id = record.Uid,
                    FullName = name,
                    Email = email,
                    Role = role
                };

                await _db.Collection("Users")
                    .Document(record.Uid)
                    .SetAsync(user);
            }
        }

        public async Task<List<WorkoutLog>> GetLogsAsync(
            string userId, string? exerciseId = null)
        {
            var snapshot = await _db.Collection("WorkoutLogs")
                .WhereEqualTo("UserId", userId)
                .GetSnapshotAsync();

            var logs = snapshot.Documents
                .Select(d => d.ConvertTo<WorkoutLog>())
                .Where(l => string.IsNullOrWhiteSpace(exerciseId)
                    || l.ExerciseId == exerciseId)
                .OrderByDescending(l => l.WorkoutDate)
                .ToList();

            return logs;
        }
        public async Task<WorkoutLog?> GetLogAsync(string id)
        {
            var snapshot = await _db.Collection("WorkoutLogs")
                .Document(id)
                .GetSnapshotAsync();

            return snapshot.Exists
                ? snapshot.ConvertTo<WorkoutLog>()
                : null;
        }
        public async Task AddLogAsync(WorkoutLog log)
        {
            await _db.Collection("WorkoutLogs")
                .AddAsync(log);
        }

        public async Task SaveLogAsync(WorkoutLog log)
        {
            await _db.Collection("WorkoutLogs")
                .Document(log.Id)
                .SetAsync(log);
        }

        public async Task<List<PersonalRecord>> GetPRsAsync(
            string userId)
        {
            var snapshot = await _db.Collection("PersonalRecords")
                .WhereEqualTo("UserId", userId)
                .GetSnapshotAsync();

            return snapshot.Documents
                .Select(d => d.ConvertTo<PersonalRecord>())
                .ToList();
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

        public async Task<User?> GetUserByEmailAsync(string email)
        {
            var snap = await _db.Collection("Users").WhereEqualTo("Email", email).Limit(1).GetSnapshotAsync();
            return snap.Count == 0 ? null : snap.Documents[0].ConvertTo<User>();
        }

        // all requests that involve this user (as client or trainer), with names filled in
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