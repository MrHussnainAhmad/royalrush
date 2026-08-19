using UnityEngine;

/// <summary>
/// Describes how far a chunk extends behind and in front of its pivot.
/// Chunks without this component continue to use LevelGenerator's default
/// chunk length.
/// </summary>
public sealed class ChunkDimensions : MonoBehaviour
{
    [SerializeField, Min(0.1f)] float backExtent = 4.75f;
    [SerializeField, Min(0.1f)] float frontExtent = 4.75f;
    [Tooltip("Relative chance of choosing this prefab from the random chunk list.")]
    [SerializeField, Range(0.01f, 1f)] float randomSelectionWeight = 1f;
    [SerializeField, HideInInspector] int configurationVersion;

    public float BackExtent => Mathf.Max(0.1f, backExtent);
    public float FrontExtent => Mathf.Max(0.1f, frontExtent);
    public float TotalLength => BackExtent + FrontExtent;
    public float RandomSelectionWeight =>
        Mathf.Clamp(randomSelectionWeight, 0.01f, 1f);
    public int ConfigurationVersion => configurationVersion;
}
