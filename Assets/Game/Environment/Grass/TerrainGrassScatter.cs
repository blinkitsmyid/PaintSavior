using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class TerrainGrassScatter : MonoBehaviour
{
    [Header("Variants")]
    public Mesh[] meshes = Array.Empty<Mesh>();
    public Material[] materials = Array.Empty<Material>();

    [Header("Distribution")]
    [Min(0f), Tooltip("Average plant count per square metre.")]
    public float densityPerSquareMetre = 1.5f;
    [Min(0f), Tooltip("Minimum spacing between plants in metres.")]
    public float minDistance = 0.18f;
    [Min(0f)] public float spacingVariation = 0.12f;
    public int randomSeed = 12345;

    [Header("Size variation")]
    [Min(0f)] public float minHeight = 0.65f;
    [Min(0f)] public float maxHeight = 1.35f;
    [Min(0f)] public float minWidth = 0.75f;
    [Min(0f)] public float maxWidth = 1.25f;

    [HideInInspector] public Mesh[] generatedMeshes = Array.Empty<Mesh>();
    [HideInInspector] public Material[] generatedMaterials = Array.Empty<Material>();
    [HideInInspector] public GameObject generatedRoot;
    [HideInInspector] public bool generated;

    private void OnValidate()
    {
        maxHeight = Mathf.Max(minHeight, maxHeight);
        maxWidth = Mathf.Max(minWidth, maxWidth);
        spacingVariation = Mathf.Max(0f, spacingVariation);
    }
}
