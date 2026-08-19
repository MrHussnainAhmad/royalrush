using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class CharacterCatalogBuilder
{
    const string CatalogPath = "Assets/Resources/CharacterCatalog.asset";
    const string CharactersRoot = "Assets/Characters";
    const string ButtonSpritePath = "Assets/Images/textholderblack(full).png";
    const string BackgroundSpritePath = "Assets/Images/AI/RoyalRush_Shop_BG.png";
    const string Idle1Path = "Assets/Mixamo/New/idle1.anim";
    const string Idle2Path = "Assets/Mixamo/New/idle2.anim";
    const string Idle3Path = "Assets/Mixamo/New/idle3.anim";
    const string FemaleIdlePath = "Assets/Mixamo/New/girl1.anim";
    const string NinjaIdlePath = "Assets/Mixamo/New/ninjaidle.anim";
    const string KneelingIdlePath = "Assets/Mixamo/New/kneelingidle.anim";

    readonly struct SourceCharacter
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string Path;
        public readonly GameObject Model;

        public SourceCharacter(string id, string displayName, string path,
            GameObject model)
        {
            Id = id;
            DisplayName = displayName;
            Path = path;
            Model = model;
        }
    }

    readonly struct CharacterTuning
    {
        public readonly Vector3 Rotation;
        public readonly float Scale;
        public readonly float GroundOffset;

        public CharacterTuning(Vector3 rotation, float scale, float groundOffset)
        {
            Rotation = rotation;
            Scale = Mathf.Max(0.01f, scale);
            GroundOffset = groundOffset;
        }
    }

    readonly struct CharacterPriceBand
    {
        public readonly string Key;
        public readonly int Minimum;
        public readonly int Maximum;
        public readonly int Step;

        public CharacterPriceBand(string key, int minimum, int maximum,
            int step)
        {
            Key = key;
            Minimum = minimum;
            Maximum = maximum;
            Step = step;
        }

        public bool IsValidPrice(int price)
        {
            return price >= Minimum && price <= Maximum &&
                (price - Minimum) % Step == 0;
        }
    }

    static CharacterCatalogBuilder()
    {
        EditorApplication.delayCall += EnsureCatalog;
    }

    [MenuItem("Royal Rush/Rebuild Character Catalog")]
    public static void RebuildCatalog()
    {
        EnsureCatalog();
    }

    static void EnsureCatalog()
    {
        CharacterCatalog catalog =
            AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CatalogPath);
        if (catalog == null || !AssetDatabase.IsValidFolder(CharactersRoot))
        {
            return;
        }

        EnsureCcModelsAreHumanoid();
        List<SourceCharacter> sources = DiscoverMixedCharacters();
        SerializedObject serializedCatalog = new SerializedObject(catalog);
        SerializedProperty characters = serializedCatalog.FindProperty("characters");
        SerializedProperty legacyModels = serializedCatalog.FindProperty("models");
        SerializedProperty buttonSprite = serializedCatalog.FindProperty("buttonSprite");
        SerializedProperty backgroundSprite =
            serializedCatalog.FindProperty("backgroundSprite");
        if (characters == null || legacyModels == null || buttonSprite == null ||
            backgroundSprite == null)
        {
            return;
        }

        Dictionary<string, CharacterTuning> savedTuning =
            ReadExistingTuning(characters);
        Dictionary<string, int> savedPrices = ReadExistingPrices(characters);
        Dictionary<string, int> savedCurrencies = ReadExistingCurrencies(characters);
        Dictionary<string, string> savedNames = ReadExistingNames(characters);
        Dictionary<string, int> assignedPrices = AssignCharacterPrices(sources,
            savedPrices);
        AnimationClip idle1 = AssetDatabase.LoadAssetAtPath<AnimationClip>(Idle1Path);
        AnimationClip idle2 = AssetDatabase.LoadAssetAtPath<AnimationClip>(Idle2Path);
        AnimationClip idle3 = AssetDatabase.LoadAssetAtPath<AnimationClip>(Idle3Path);
        AnimationClip femaleIdle =
            AssetDatabase.LoadAssetAtPath<AnimationClip>(FemaleIdlePath);
        AnimationClip ninjaIdle =
            AssetDatabase.LoadAssetAtPath<AnimationClip>(NinjaIdlePath);
        AnimationClip kneelingIdle =
            AssetDatabase.LoadAssetAtPath<AnimationClip>(KneelingIdlePath);
        bool changed = characters.arraySize != sources.Count ||
            legacyModels.arraySize != sources.Count;
        characters.arraySize = sources.Count;
        legacyModels.arraySize = sources.Count;

        for (int i = 0; i < sources.Count; i++)
        {
            SourceCharacter source = sources[i];
            SerializedProperty definition = characters.GetArrayElementAtIndex(i);
            changed |= SetString(definition.FindPropertyRelative("id"), source.Id);
            
            string assignedName = savedNames.TryGetValue(source.Id, out string existingName)
                && !string.IsNullOrEmpty(existingName) ? existingName : source.DisplayName;
            changed |= SetString(definition.FindPropertyRelative("displayName"), assignedName);
                
            changed |= SetObject(definition.FindPropertyRelative("model"),
                source.Model);
                
            int assignedPrice = savedPrices.TryGetValue(source.Id, out int existingPrice)
                ? Mathf.Max(1, existingPrice)
                : assignedPrices.TryGetValue(source.Id, out int categoryPrice)
                    ? categoryPrice
                    : 1;
            if (IsCcPath(source.Path) && !savedPrices.ContainsKey(source.Id))
            {
                assignedPrice = 1;
            }

            changed |= SetInt(definition.FindPropertyRelative("price"),
                assignedPrice);
                
            int currency = savedCurrencies.TryGetValue(source.Id, out int existingCurrency)
                ? existingCurrency
                : IsCcPath(source.Path)
                    ? (int)CharacterPurchaseCurrency.MagicRune
                    : (int)CharacterPurchaseCurrency.Coins;
            changed |= SetInt(definition.FindPropertyRelative("purchaseCurrency"),
                currency);
            AnimationClip assignedIdle = ResolveIdleAnimation(source, idle1,
                idle2, idle3, femaleIdle, ninjaIdle, kneelingIdle);
            changed |= SetObject(definition.FindPropertyRelative("idleAnimation"),
                assignedIdle);

            CharacterTuning tuning = savedTuning.TryGetValue(source.Id,
                out CharacterTuning existing)
                ? existing
                : new CharacterTuning(Vector3.zero, 1f, 0f);
            changed |= SetVector3(definition.FindPropertyRelative("rotationOffset"),
                tuning.Rotation);
            changed |= SetFloat(definition.FindPropertyRelative("scaleMultiplier"),
                tuning.Scale);
            changed |= SetFloat(definition.FindPropertyRelative("groundOffset"),
                tuning.GroundOffset);
            changed |= SetObject(legacyModels.GetArrayElementAtIndex(i),
                source.Model);
        }

        Sprite expectedButton =
            AssetDatabase.LoadAssetAtPath<Sprite>(ButtonSpritePath);
        changed |= SetObject(buttonSprite, expectedButton);

        Sprite expectedBackground =
            AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundSpritePath);
        changed |= SetObject(backgroundSprite, expectedBackground);

        if (!changed)
        {
            return;
        }

        serializedCatalog.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssetIfDirty(catalog);
        Debug.Log($"Character catalog rebuilt with {sources.Count} current, " +
            "mixed characters. Deleted model references were removed.");
    }

    static List<SourceCharacter> DiscoverMixedCharacters()
    {
        string[] guids = AssetDatabase.FindAssets("t:Model",
            new[] { CharactersRoot });
        Dictionary<string, List<SourceCharacter>> groups =
            new Dictionary<string, List<SourceCharacter>>(StringComparer.Ordinal);

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            string extension = Path.GetExtension(path);
            if (!extension.Equals(".fbx", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".dae", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null || !HasRenderableMesh(model))
            {
                Debug.LogWarning($"Skipping character model that is not " +
                    $"renderable: {path}");
                continue;
            }

            // CC characters are Magic Rune shop entries. Keep them catalogued for
            // purchase even when Humanoid avatar mapping still needs a Unity
            // reimport; runtime idle/play uses the avatar when it becomes valid.
            if (!IsCcPath(path) &&
                !CharacterVisualLoader.HasValidHumanoidAvatar(model))
            {
                Debug.LogWarning($"Skipping character model that is not a " +
                    $"renderable Humanoid: {path}");
                continue;
            }

            if (IsCcPath(path) &&
                !CharacterVisualLoader.HasValidHumanoidAvatar(model))
            {
                Debug.LogWarning($"CC character catalogued without a valid " +
                    $"Humanoid avatar yet (purchaseable, idle may be static): " +
                    path);
            }

            string id = BuildStableId(path, guid);
            SourceCharacter source = new SourceCharacter(id,
                BuildDisplayName(path), path, model);
            string group = GetSourceGroup(path);
            if (!groups.TryGetValue(group, out List<SourceCharacter> list))
            {
                list = new List<SourceCharacter>();
                groups.Add(group, list);
            }

            list.Add(source);
        }

        List<string> groupNames = new List<string>(groups.Keys);
        groupNames.Sort(StringComparer.OrdinalIgnoreCase);
        foreach (List<SourceCharacter> group in groups.Values)
        {
            group.Sort((left, right) =>
                string.Compare(left.DisplayName, right.DisplayName,
                    StringComparison.OrdinalIgnoreCase));
        }

        // Round-robin the independently shuffled folders. Medieval and
        // Mixamo/Maximo characters therefore appear mixed instead of in packs.
        List<SourceCharacter> mixed = new List<SourceCharacter>(guids.Length);
        bool added;
        int index = 0;
        do
        {
            added = false;
            foreach (string groupName in groupNames)
            {
                List<SourceCharacter> group = groups[groupName];
                if (index >= group.Count)
                {
                    continue;
                }

                mixed.Add(group[index]);
                added = true;
            }

            index++;
        }
        while (added);

        return mixed;
    }

    static Dictionary<string, CharacterTuning> ReadExistingTuning(
        SerializedProperty characters)
    {
        Dictionary<string, CharacterTuning> tuning =
            new Dictionary<string, CharacterTuning>(StringComparer.Ordinal);
        for (int i = 0; i < characters.arraySize; i++)
        {
            SerializedProperty definition = characters.GetArrayElementAtIndex(i);
            string id = definition.FindPropertyRelative("id")?.stringValue;
            if (string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            Vector3 rotation = definition.FindPropertyRelative("rotationOffset")
                ?.vector3Value ?? Vector3.zero;
            float scale = definition.FindPropertyRelative("scaleMultiplier")
                ?.floatValue ?? 1f;
            float ground = definition.FindPropertyRelative("groundOffset")
                ?.floatValue ?? 0f;
            tuning[id] = new CharacterTuning(rotation, scale, ground);
        }

        return tuning;
    }

    static Dictionary<string, int> ReadExistingPrices(
        SerializedProperty characters)
    {
        Dictionary<string, int> prices =
            new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < characters.arraySize; i++)
        {
            SerializedProperty definition = characters.GetArrayElementAtIndex(i);
            string id = definition.FindPropertyRelative("id")?.stringValue;
            SerializedProperty price = definition.FindPropertyRelative("price");
            if (!string.IsNullOrWhiteSpace(id) && price != null)
            {
                prices[id] = price.intValue;
            }
        }

        return prices;
    }

    static Dictionary<string, int> AssignCharacterPrices(
        List<SourceCharacter> sources, Dictionary<string, int> savedPrices)
    {
        Dictionary<string, List<SourceCharacter>> categoryCharacters =
            new Dictionary<string, List<SourceCharacter>>(StringComparer.Ordinal);
        Dictionary<string, CharacterPriceBand> categoryBands =
            new Dictionary<string, CharacterPriceBand>(StringComparer.Ordinal);
        Dictionary<string, int> result =
            new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (SourceCharacter source in sources)
        {
            if (!TryGetPriceBand(source.Path, out CharacterPriceBand band))
            {
                continue;
            }

            if (!categoryCharacters.TryGetValue(band.Key,
                    out List<SourceCharacter> category))
            {
                category = new List<SourceCharacter>();
                categoryCharacters.Add(band.Key, category);
                categoryBands.Add(band.Key, band);
            }

            category.Add(source);
        }

        foreach (KeyValuePair<string, List<SourceCharacter>> categoryPair in
                 categoryCharacters)
        {
            List<SourceCharacter> category = categoryPair.Value;
            CharacterPriceBand band = categoryBands[categoryPair.Key];
            category.Sort((left, right) => string.Compare(left.Id, right.Id,
                StringComparison.Ordinal));
            HashSet<int> usedPrices = new HashSet<int>();

            foreach (SourceCharacter source in category)
            {
                if (savedPrices.TryGetValue(source.Id, out int savedPrice) &&
                    band.IsValidPrice(savedPrice) && usedPrices.Add(savedPrice))
                {
                    result[source.Id] = savedPrice;
                    continue;
                }

                int slotCount = ((band.Maximum - band.Minimum) / band.Step) + 1;
                int firstSlot = (int)(StableHash(source.Id + "|price") %
                    (uint)slotCount);
                for (int offset = 0; offset < slotCount; offset++)
                {
                    int slot = (firstSlot + offset) % slotCount;
                    int candidate = band.Minimum + slot * band.Step;
                    if (!usedPrices.Add(candidate))
                    {
                        continue;
                    }

                    result[source.Id] = candidate;
                    break;
                }
            }
        }

        return result;
    }

    static bool TryGetPriceBand(string path, out CharacterPriceBand band)
    {
        string normalizedPath = path.Replace('\\', '/');
        if (IsCcPath(normalizedPath))
        {
            band = new CharacterPriceBand("cc_magic_rune", 1, 1, 1);
            return true;
        }

        bool isFemale = normalizedPath.IndexOf("/Female/",
            StringComparison.OrdinalIgnoreCase) >= 0;
        bool isMale = normalizedPath.IndexOf("/Male/",
            StringComparison.OrdinalIgnoreCase) >= 0;
        bool isMedieval = normalizedPath.IndexOf("/Medieval_3D/",
            StringComparison.OrdinalIgnoreCase) >= 0;
        bool isMixamo = normalizedPath.IndexOf("/Maximo/",
            StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalizedPath.IndexOf("/Mixamo/",
                StringComparison.OrdinalIgnoreCase) >= 0;

        if (isMedieval && isFemale)
        {
            band = new CharacterPriceBand("medieval_female", 3000, 6000, 100);
            return true;
        }

        if (isMedieval && isMale)
        {
            band = new CharacterPriceBand("medieval_male", 6000, 9000, 100);
            return true;
        }

        if (isMixamo && isFemale)
        {
            band = new CharacterPriceBand("mixamo_female", 10000, 30000, 500);
            return true;
        }

        if (isMixamo && isMale)
        {
            band = new CharacterPriceBand("mixamo_male", 30000, 100000, 1000);
            return true;
        }

        band = default;
        return false;
    }

    static void EnsureCcModelsAreHumanoid()
    {
        if (!AssetDatabase.IsValidFolder(CharactersRoot + "/CC"))
        {
            return;
        }

        string[] guids = AssetDatabase.FindAssets("t:Model",
            new[] { CharactersRoot + "/CC" });
        bool importedAny = false;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid).Replace('\\', '/');
            string extension = Path.GetExtension(path);
            if (!extension.Equals(".fbx", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".dae", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                continue;
            }

            if (importer.animationType == ModelImporterAnimationType.Human &&
                importer.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel)
            {
                continue;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
            importedAny = true;
        }

        if (importedAny)
        {
            AssetDatabase.Refresh();
        }
    }

    static bool IsCcPath(string path)
    {
        return path.Replace('\\', '/').IndexOf("/CC/",
            StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool HasRenderableMesh(GameObject model)
    {
        return model.GetComponentInChildren<SkinnedMeshRenderer>(true) != null ||
            model.GetComponentInChildren<MeshRenderer>(true) != null;
    }

    static AnimationClip ResolveIdleAnimation(SourceCharacter source,
        AnimationClip idle1, AnimationClip idle2, AnimationClip idle3,
        AnimationClip femaleIdle, AnimationClip ninjaIdle,
        AnimationClip kneelingIdle)
    {
        string normalizedPath = source.Path.Replace('\\', '/');
        string modelName = Path.GetFileNameWithoutExtension(source.Path);
        bool isFemale = normalizedPath.IndexOf("/Female/",
            StringComparison.OrdinalIgnoreCase) >= 0;
        bool isMedieval = normalizedPath.IndexOf("/Medieval_3D/",
            StringComparison.OrdinalIgnoreCase) >= 0;
        bool isMixamo = normalizedPath.IndexOf("/Maximo/",
            StringComparison.OrdinalIgnoreCase) >= 0 ||
            normalizedPath.IndexOf("/Mixamo/",
                StringComparison.OrdinalIgnoreCase) >= 0;
        bool isCc = IsCcPath(normalizedPath);

        if (isFemale || IsCcFemaleCharacter(normalizedPath, modelName))
        {
            return femaleIdle;
        }

        if (modelName.Equals("Ninja", StringComparison.OrdinalIgnoreCase))
        {
            return ninjaIdle;
        }

        if (isMixamo && IsKneelingCharacter(modelName))
        {
            return kneelingIdle;
        }

        // Stable 3-way pick so each character always gets the same clip
        // but distribution is spread across idle1/idle2/idle3.
        uint bucket = StableHash(source.Id) % 3u;
        if (bucket == 0u) return idle1;
        if (bucket == 1u) return idle2;
        return idle3;
    }

    static bool IsCcFemaleCharacter(string path, string modelName)
    {
        if (!IsCcPath(path))
        {
            return false;
        }

        string folder = GetCcFolderName(path);
        return folder.IndexOf("Girl", StringComparison.OrdinalIgnoreCase) >= 0 ||
            folder.IndexOf("Lady", StringComparison.OrdinalIgnoreCase) >= 0 ||
            folder.Equals("Chara", StringComparison.OrdinalIgnoreCase) ||
            modelName.IndexOf("Girl", StringComparison.OrdinalIgnoreCase) >= 0 ||
            modelName.IndexOf("Wenet", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static bool IsKneelingCharacter(string modelName)
    {
        return modelName.Equals("Prince", StringComparison.OrdinalIgnoreCase) ||
            modelName.Equals("Knight", StringComparison.OrdinalIgnoreCase) ||
            modelName.Equals("Morak", StringComparison.OrdinalIgnoreCase) ||
            modelName.Equals("Noface", StringComparison.OrdinalIgnoreCase);
    }

    static bool StableAlternate(string value)
    {
        return (StableHash(value) & 4u) == 0u;
    }

    static uint StableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char character in value)
            {
                hash ^= char.ToLowerInvariant(character);
                hash *= 16777619u;
            }

            return hash;
        }
    }

    static string GetSourceGroup(string path)
    {
        string relative = path.Substring(CharactersRoot.Length).TrimStart('/');
        int slash = relative.IndexOf('/');
        if (slash < 0)
        {
            return "Root";
        }

        string folder = relative.Substring(0, slash);
        return folder.Equals("Maximo", StringComparison.OrdinalIgnoreCase) ||
            folder.Equals("Mixamo", StringComparison.OrdinalIgnoreCase)
            ? "Mixamo"
            : folder;
    }

    static string BuildStableId(string path, string guid)
    {
        if (IsCcPath(path))
        {
            string folderSlug = Slugify(GetCcFolderName(path));
            return string.IsNullOrEmpty(folderSlug)
                ? "cc_" + guid.Substring(0, 8)
                : "cc_" + folderSlug;
        }

        string fileName = Path.GetFileNameWithoutExtension(path);
        string lower = fileName.ToLowerInvariant();
        if (path.IndexOf("/Medieval_3D/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            if (lower == "king") return "medieval_king";
            if (lower == "queen") return "queen";
            if (lower.StartsWith("city_dwellers_"))
                return lower.Replace("city_dwellers_", "city_dweller_");
            if (lower.StartsWith("rich_citizzens_"))
                return lower.Replace("rich_citizzens_", "rich_citizen_");
            return Slugify(lower);
        }

        if (lower == "character (2)") return "royal_knight";
        if (lower == "character (1)") return "adventurer";
        string slug = Slugify(lower);
        return string.IsNullOrEmpty(slug)
            ? "runner_" + guid.Substring(0, 8)
            : "runner_" + slug;
    }

    static string BuildDisplayName(string path)
    {
        if (IsCcPath(path))
        {
            return ObjectNames.NicifyVariableName(GetCcFolderName(path)
                .Replace('-', '_'));
        }

        string value = Path.GetFileNameWithoutExtension(path)
            .Replace("city_dwellers", "city_dweller")
            .Replace("rich_citizzens", "rich_citizen")
            .Replace('-', '_');
        if (value.Equals("king", StringComparison.OrdinalIgnoreCase) &&
            path.IndexOf("/Medieval_3D/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "Medieval King";
        }

        return ObjectNames.NicifyVariableName(value);
    }

    static string GetCcFolderName(string path)
    {
        string normalized = path.Replace('\\', '/');
        const string ccRoot = "/Characters/CC/";
        int start = normalized.IndexOf(ccRoot, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return Path.GetFileNameWithoutExtension(path);
        }

        string relative = normalized.Substring(start + ccRoot.Length);
        int slash = relative.IndexOf('/');
        return slash < 0 ? relative : relative.Substring(0, slash);
    }

    static string Slugify(string value)
    {
        char[] buffer = new char[value.Length];
        int length = 0;
        bool previousSeparator = false;
        foreach (char character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                buffer[length++] = char.ToLowerInvariant(character);
                previousSeparator = false;
            }
            else if (!previousSeparator && length > 0)
            {
                buffer[length++] = '_';
                previousSeparator = true;
            }
        }

        if (length > 0 && buffer[length - 1] == '_')
        {
            length--;
        }

        return new string(buffer, 0, length);
    }

    static bool SetString(SerializedProperty property, string value)
    {
        if (property == null || property.stringValue == value) return false;
        property.stringValue = value;
        return true;
    }

    static bool SetInt(SerializedProperty property, int value)
    {
        if (property == null || property.intValue == value) return false;
        property.intValue = value;
        return true;
    }

    static bool SetFloat(SerializedProperty property, float value)
    {
        if (property == null || Mathf.Approximately(property.floatValue, value))
            return false;
        property.floatValue = value;
        return true;
    }

    static bool SetVector3(SerializedProperty property, Vector3 value)
    {
        if (property == null || property.vector3Value == value) return false;
        property.vector3Value = value;
        return true;
    }

    static bool SetObject(SerializedProperty property, UnityEngine.Object value)
    {
        if (property == null || property.objectReferenceValue == value) return false;
        property.objectReferenceValue = value;
        return true;
    }
    static Dictionary<string, string> ReadExistingNames(SerializedProperty characters)
    {
        Dictionary<string, string> result = new Dictionary<string, string>();
        for (int i = 0; i < characters.arraySize; i++)
        {
            SerializedProperty element = characters.GetArrayElementAtIndex(i);
            string id = element.FindPropertyRelative("id").stringValue;
            string name = element.FindPropertyRelative("displayName").stringValue;
            result[id] = name;
        }
        return result;
    }

    static Dictionary<string, int> ReadExistingCurrencies(SerializedProperty characters)
    {
        Dictionary<string, int> result = new Dictionary<string, int>();
        for (int i = 0; i < characters.arraySize; i++)
        {
            SerializedProperty element = characters.GetArrayElementAtIndex(i);
            string id = element.FindPropertyRelative("id").stringValue;
            int currency = element.FindPropertyRelative("purchaseCurrency").intValue;
            result[id] = currency;
        }
        return result;
    }
}
