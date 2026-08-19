using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
internal static class RoyalRushGameViewPresets
{
    const string PresetName = "1080x2400 Mobile Portrait";
    const int PresetWidth = 1080;
    const int PresetHeight = 2400;

    static readonly BindingFlags AllMembers = BindingFlags.Public |
        BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static RoyalRushGameViewPresets()
    {
        EditorApplication.delayCall += EnsureMobilePreset;
    }

    [MenuItem("Royal Rush/Add 1080x2400 Mobile Game View")]
    public static void EnsureMobilePreset()
    {
        try
        {
            Type sizesType = FindEditorType("GameViewSizes");
            Type sizeType = FindEditorType("GameViewSize");
            Type sizeModeType = FindEditorType("GameViewSizeType");
            Type groupType = FindEditorType("GameViewSizeGroupType");

            if (sizesType == null || sizeType == null || sizeModeType == null ||
                groupType == null)
            {
                return;
            }

            object sizes = GetSingletonInstance(sizesType);
            MethodInfo getGroup = sizesType.GetMethods(AllMembers)
                .FirstOrDefault(method => method.Name == "GetGroup" &&
                    method.GetParameters().Length == 1);

            if (sizes == null || getGroup == null)
            {
                return;
            }

            AddToGroupIfAvailable(sizes, getGroup, groupType, sizeType,
                sizeModeType, "Android");
            AddToGroupIfAvailable(sizes, getGroup, groupType, sizeType,
                sizeModeType, "Standalone");

            MethodInfo saveMethod = sizesType.GetMethod("SaveToHDD", AllMembers);
            saveMethod?.Invoke(sizes, null);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Could not add the Royal Rush mobile Game View preset: " +
                exception.GetBaseException().Message);
        }
    }

    static void AddToGroupIfAvailable(object sizes, MethodInfo getGroup,
        Type groupType, Type sizeType, Type sizeModeType, string groupName)
    {
        if (!Enum.GetNames(groupType).Contains(groupName))
        {
            return;
        }

        object groupValue = Enum.Parse(groupType, groupName);
        object group = getGroup.Invoke(sizes, new[] { groupValue });
        if (group == null || ContainsPreset(group))
        {
            return;
        }

        object sizeMode = Enum.Parse(sizeModeType, "FixedResolution");
        object newSize = CreateGameViewSize(sizeType, sizeModeType, sizeMode);
        if (newSize == null)
        {
            return;
        }

        MethodInfo addCustomSize = group.GetType().GetMethods(AllMembers)
            .FirstOrDefault(method => method.Name == "AddCustomSize" &&
                method.GetParameters().Length == 1);
        addCustomSize?.Invoke(group, new[] { newSize });
    }

    static bool ContainsPreset(object group)
    {
        MethodInfo getDisplayTexts = group.GetType().GetMethod("GetDisplayTexts",
            AllMembers);
        if (getDisplayTexts?.Invoke(group, null) is not IEnumerable displayTexts)
        {
            return false;
        }

        foreach (object displayText in displayTexts)
        {
            string value = displayText?.ToString()?.Replace(" ", string.Empty);
            if (value != null && (value.Contains(PresetName.Replace(" ", string.Empty)) ||
                value.Contains($"{PresetWidth}x{PresetHeight}")))
            {
                return true;
            }
        }

        return false;
    }

    static object CreateGameViewSize(Type sizeType, Type sizeModeType,
        object sizeMode)
    {
        foreach (ConstructorInfo constructor in sizeType.GetConstructors(AllMembers))
        {
            ParameterInfo[] parameters = constructor.GetParameters();
            if (!parameters.Any(parameter => parameter.ParameterType == sizeModeType))
            {
                continue;
            }

            object[] arguments = new object[parameters.Length];
            int integerIndex = 0;
            bool supported = true;

            for (int i = 0; i < parameters.Length; i++)
            {
                Type parameterType = parameters[i].ParameterType;
                if (parameterType == sizeModeType)
                {
                    arguments[i] = sizeMode;
                }
                else if (parameterType == typeof(int))
                {
                    arguments[i] = integerIndex++ == 0 ? PresetWidth : PresetHeight;
                }
                else if (parameterType == typeof(string))
                {
                    arguments[i] = PresetName;
                }
                else if (parameters[i].HasDefaultValue)
                {
                    arguments[i] = parameters[i].DefaultValue;
                }
                else
                {
                    supported = false;
                    break;
                }
            }

            if (supported && integerIndex >= 2)
            {
                return constructor.Invoke(arguments);
            }
        }

        return null;
    }

    static object GetSingletonInstance(Type sizesType)
    {
        Type singletonType = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        PropertyInfo instanceProperty = singletonType.GetProperty("instance",
            AllMembers);
        return instanceProperty?.GetValue(null);
    }

    static Type FindEditorType(string typeName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type exactType = assembly.GetType($"UnityEditor.{typeName}");
            if (exactType != null)
            {
                return exactType;
            }

            try
            {
                Type matchingType = assembly.GetTypes()
                    .FirstOrDefault(type => type.Name == typeName);
                if (matchingType != null)
                {
                    return matchingType;
                }
            }
            catch (ReflectionTypeLoadException)
            {
                // Some optional editor assemblies cannot load on every platform.
            }
        }

        return null;
    }
}
