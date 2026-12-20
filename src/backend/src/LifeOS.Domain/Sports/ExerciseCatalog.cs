namespace LifeOS.Domain.Sports;

/// <summary>
/// Fixed lists of the exercise card (ADR 0028): 36 muscles grouped in 16 zones, drawn on the front and back
/// silhouettes; type, contraction, level and equipment. Deep muscles that are not drawn are filed under the nearest
/// visible one (rotator cuff under the rear deltoid, psoas under the hip flexors, piriformis under the glutes,
/// tibialis posterior under the calves). A muscle has no side.
/// </summary>
public static class ExerciseCatalog
{
    public static readonly IReadOnlyDictionary<string, string> Zones = new Dictionary<string, string>
    {
        ["neck"] = "Cou",
        ["shoulders"] = "Épaules",
        ["chest"] = "Pectoraux",
        ["upper_back"] = "Haut du dos",
        ["lower_back"] = "Lombaires",
        ["abs"] = "Abdominaux",
        ["obliques"] = "Obliques",
        ["biceps"] = "Biceps",
        ["triceps"] = "Triceps",
        ["forearms"] = "Avant-bras",
        ["hips"] = "Hanches",
        ["glutes"] = "Fessiers",
        ["quadriceps"] = "Quadriceps",
        ["hamstrings"] = "Ischios",
        ["adductors"] = "Adducteurs",
        ["calves"] = "Mollets",
    };

    /// <summary>Muscle code → (French name, zone code). Codes match the silhouette's paths.</summary>
    public static readonly IReadOnlyDictionary<string, (string Name, string Zone)> MuscleZones = new Dictionary<string, (string, string)>
    {
        ["neck"] = ("Sterno-cléido-mastoïdien", "neck"),
        ["nape"] = ("Nuque", "neck"),
        ["traps-upper"] = ("Trapèze supérieur", "neck"),
        ["shoulder-front"] = ("Deltoïde antérieur", "shoulders"),
        ["shoulder-side"] = ("Deltoïde latéral", "shoulders"),
        ["deltoid-rear"] = ("Deltoïde postérieur", "shoulders"),
        ["chest-upper"] = ("Pectoral haut", "chest"),
        ["chest-lower"] = ("Pectoral bas", "chest"),
        ["serratus-anterior"] = ("Dentelé antérieur", "chest"),
        ["traps-mid"] = ("Trapèze moyen et rhomboïdes", "upper_back"),
        ["traps-lower"] = ("Trapèze inférieur", "upper_back"),
        ["lats-upper"] = ("Grand dorsal haut", "upper_back"),
        ["lats-mid"] = ("Grand dorsal milieu", "upper_back"),
        ["lats-lower"] = ("Grand dorsal bas", "upper_back"),
        ["lower-back-erectors"] = ("Érecteurs du rachis", "lower_back"),
        ["lower-back-ql"] = ("Carré des lombes", "lower_back"),
        ["abs-upper"] = ("Grand droit haut", "abs"),
        ["abs-lower"] = ("Grand droit bas", "abs"),
        ["obliques"] = ("Obliques", "obliques"),
        ["biceps"] = ("Biceps", "biceps"),
        ["triceps-long"] = ("Triceps, long chef", "triceps"),
        ["triceps-lateral"] = ("Triceps, vaste latéral", "triceps"),
        ["forearm"] = ("Avant-bras", "forearms"),
        ["forearm-flexors"] = ("Fléchisseurs du poignet", "forearms"),
        ["forearm-extensors"] = ("Extenseurs du poignet", "forearms"),
        ["hip-flexor"] = ("Fléchisseurs de hanche", "hips"),
        ["gluteus-maximus"] = ("Grand fessier", "glutes"),
        ["gluteus-medius"] = ("Moyen fessier", "glutes"),
        ["quads"] = ("Quadriceps", "quadriceps"),
        ["hamstrings-medial"] = ("Ischios internes", "hamstrings"),
        ["hamstrings-lateral"] = ("Biceps fémoral", "hamstrings"),
        ["adductors"] = ("Adducteurs", "adductors"),
        ["calves-gastroc-medial"] = ("Gastrocnémien interne", "calves"),
        ["calves-gastroc-lateral"] = ("Gastrocnémien externe", "calves"),
        ["calves-soleus"] = ("Soléaire", "calves"),
        ["tibialis-anterior"] = ("Jambier antérieur", "calves"),
    };

    public static readonly IReadOnlyDictionary<string, string> Muscles = MuscleZones.ToDictionary(m => m.Key, m => m.Value.Name);

    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        ["strength"] = "Renforcement",
        ["core"] = "Gainage",
        ["mobility"] = "Mobilité",
        ["stretch"] = "Étirement",
        ["cardio"] = "Cardio",
        ["crossfit"] = "CrossFit",
    };

    public static readonly IReadOnlyDictionary<string, string> Contractions = new Dictionary<string, string>
    {
        ["concentric_eccentric"] = "Concentrique et excentrique",
        ["isometric"] = "Isométrique",
        ["eccentric"] = "Excentrique",
        ["static_stretch"] = "Étirement statique",
        ["active_mobility"] = "Mobilité active",
        ["motor_control"] = "Contrôle moteur",
    };

    public static readonly IReadOnlyDictionary<string, string> Levels = new Dictionary<string, string>
    {
        ["beginner"] = "Débutant",
        ["intermediate"] = "Intermédiaire",
        ["advanced"] = "Avancé",
    };

    public static readonly IReadOnlyDictionary<string, string> Equipment = new Dictionary<string, string>
    {
        ["bodyweight"] = "Poids du corps",
        ["mat"] = "Tapis",
        ["band"] = "Élastique",
        ["dumbbell"] = "Haltère",
        ["kettlebell"] = "Kettlebell",
        ["bench"] = "Banc",
        ["chair"] = "Chaise",
        ["step"] = "Marche",
        ["barbell"] = "Barre",
        ["cable"] = "Poulie",
        ["machine"] = "Machine",
        ["pullup_bar"] = "Barre de traction",
        ["foam_roller"] = "Rouleau de massage",
        ["exercise_ball"] = "Swiss ball",
        ["medicine_ball"] = "Médecine-ball",
        ["rings"] = "Anneaux",
        ["jump_rope"] = "Corde à sauter",
        ["plyo_box"] = "Box de saut",
        ["rower"] = "Rameur",
        ["assault_bike"] = "Vélo d'assaut",
        ["climbing_rope"] = "Corde à grimper",
        ["sandbag"] = "Sac de sable",
    };
}
