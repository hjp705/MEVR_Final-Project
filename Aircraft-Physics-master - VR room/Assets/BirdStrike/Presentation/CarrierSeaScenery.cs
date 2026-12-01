using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

/// <summary>Static carrier and lightweight decorative wildlife; not gameplay collision targets.</summary>
public sealed class CarrierSeaScenery : MonoBehaviour
{
    private const float SeaY = -8f;
    private readonly List<Material> materials = new List<Material>();
    private readonly List<Mesh> meshes = new List<Mesh>();
    private readonly List<Transform> dolphins = new List<Transform>();
    private static readonly Vector3[] locations = {
        new Vector3(-62, SeaY, 52), new Vector3(76, SeaY, 132), new Vector3(-90, SeaY, 220)
    };

    private Material Paint(Color color)
    {
        var shader = Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = color;
        mat.SetFloat("_Glossiness", 0.12f);
        materials.Add(mat);
        return mat;
    }
    private Transform Part(string name, Transform parent, PrimitiveType type, Vector3 position, Vector3 size, Material mat, bool collision = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        var collider = go.GetComponent<Collider>();
        collider.enabled = collision;
        if (!collision) Destroy(collider);
        var renderer = go.GetComponent<Renderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }
    public void Build()
    {
        var sea = transform.Find("Calm Sea");
        if (sea != null) sea.position = new Vector3(0, SeaY, 0);
        var oldRunway = transform.Find("Quiet Runway");
        if (oldRunway != null) oldRunway.gameObject.SetActive(false);
        var level = GameObject.Find("Level");
        var oldFloor = level != null ? level.transform.Find("Floor") : null;
        if (oldFloor != null) oldFloor.gameObject.SetActive(false);

        var deck = Paint(new Color(0.29f, 0.33f, 0.36f));
        var hull = Paint(new Color(0.22f, 0.27f, 0.30f));
        var white = Paint(new Color(0.83f, 0.85f, 0.79f));
        var yellow = Paint(new Color(0.84f, 0.66f, 0.23f));
        var glass = Paint(new Color(0.12f, 0.26f, 0.31f));
        var carrier = new GameObject("Aircraft Carrier").transform;
        carrier.SetParent(transform, false);
        // Keep the deck surface at the original ground height; never teleport the aircraft.
        Part("Flight Deck", carrier, PrimitiveType.Cube, new Vector3(0, -0.5f, 100), new Vector3(44, 1, 320), deck, true);
        Part("Hull", carrier, PrimitiveType.Cube, new Vector3(0, -4.3f, 100), new Vector3(37, 6.6f, 304), hull);
        Part("Waterline", carrier, PrimitiveType.Cube, new Vector3(0, -7.2f, 100), new Vector3(34, 0.8f, 298), hull);
        for (int side = -1; side <= 1; side += 2)
            Part("Deck Edge", carrier, PrimitiveType.Cube, new Vector3(side * 20.5f, 0.012f, 100), new Vector3(0.22f, 0.02f, 313), white);
        // Sparse runway markings, rather than a dense repeated grid.
        for (int i = 0; i < 8; i++)
            Part("Runway Centre", carrier, PrimitiveType.Cube, new Vector3(0, 0.016f, -35 + i * 38), new Vector3(0.3f, 0.025f, 10), white);
        Part("Launch Line", carrier, PrimitiveType.Cube, new Vector3(0, 0.018f, 233), new Vector3(18, 0.025f, 1), yellow);
        Part("Island Base", carrier, PrimitiveType.Cube, new Vector3(17, 3, 120), new Vector3(8, 6, 34), hull, true);
        Part("Bridge", carrier, PrimitiveType.Cube, new Vector3(17, 8, 125), new Vector3(9, 4, 18), deck, true);
        Part("Bridge Windows", carrier, PrimitiveType.Cube, new Vector3(17, 8.5f, 115.9f), new Vector3(7.6f, 1.3f, 0.1f), glass);
        Part("Mast", carrier, PrimitiveType.Cube, new Vector3(17, 15, 128), new Vector3(0.7f, 10, 0.7f), hull);
        Part("Radar", carrier, PrimitiveType.Cube, new Vector3(17, 19, 128), new Vector3(8, 0.65f, 0.8f), white);
        BuildClouds(white);
        BuildDolphins();
    }
    private void BuildClouds(Material white)
    {
        var cloudMaterial = Paint(new Color(0.88f, 0.92f, 0.93f));
        var root = new GameObject("Quiet Clouds").transform;
        root.SetParent(transform, false);
        for (int i = 0; i < 9; i++)
        {
            float angle = i * Mathf.PI * 2 / 9;
            var centre = new Vector3(Mathf.Cos(angle) * (360 + i * 24), 105 + i % 3 * 25, 100 + Mathf.Sin(angle) * 420);
            for (int j = 0; j < 3; j++)
                Part("Cloud", root, PrimitiveType.Sphere, centre + new Vector3(j * 22, j == 1 ? 7 : 0, j * 2),
                    new Vector3(50, 18 + (j == 1 ? 9 : 0), 29), cloudMaterial);
        }
    }
    private void Fin(string name, Transform parent, Vector3 a, Vector3 b, Vector3 c, Material mat)
    {
        var mesh = new Mesh { name = name };
        mesh.vertices = new[] {a, b, c};
        mesh.triangles = new[] {0, 1, 2, 2, 1, 0};
        mesh.RecalculateNormals();
        meshes.Add(mesh);
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    private void BuildDolphins()
    {
        var grey = Paint(new Color(0.38f, 0.57f, 0.64f));
        var belly = Paint(new Color(0.69f, 0.80f, 0.81f));
        for (int i = 0; i < locations.Length; i++)
        {
            var root = new GameObject("Dolphin " + (i + 1)).transform;
            root.SetParent(transform, false);
            root.position = locations[i];
            Part("Body", root, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.9f, 0.85f, 3.2f), grey);
            Part("Belly", root, PrimitiveType.Sphere, new Vector3(0, -0.19f, 0.2f), new Vector3(0.72f, 0.5f, 2.3f), belly);
            Part("Head", root, PrimitiveType.Sphere, new Vector3(0, 0.05f, 1.2f), new Vector3(0.74f, 0.65f, 0.9f), grey);
            Part("Beak", root, PrimitiveType.Sphere, new Vector3(0, -0.03f, 1.75f), new Vector3(0.34f, 0.28f, 1.0f), grey);
            Fin("Dorsal Fin", root, new Vector3(0, 0.24f, 0.2f), new Vector3(0, 1.05f, -0.3f), new Vector3(0, 0.22f, -0.7f), grey);
            Fin("Tail", root, new Vector3(-0.95f, 0, -1.9f), new Vector3(0.95f, 0, -1.9f), new Vector3(0, 0, -1.15f), grey);
            Fin("Left Flipper", root, new Vector3(-0.3f, 0, 0.5f), new Vector3(-1.15f, -0.3f, -0.3f), new Vector3(-0.3f, 0, -0.4f), grey);
            Fin("Right Flipper", root, new Vector3(0.3f, 0, 0.5f), new Vector3(1.15f, -0.3f, -0.3f), new Vector3(0.3f, 0, -0.4f), grey);
            root.gameObject.SetActive(false);
            dolphins.Add(root);
        }
    }
    private void Update()
    {
        var manager = NetworkManager.Singleton;
        // Cosmetic animation uses server time when connected; it never influences collisions or game state.
        double clock = manager != null && (manager.IsServer || manager.IsConnectedClient) ? manager.ServerTime.Time : Time.timeAsDouble;
        for (int i = 0; i < dolphins.Count; i++)
        {
            float phase = (float)((clock + i * 7.0) % 24.0);
            bool visible = phase < 2.8f;
            var dolphin = dolphins[i];
            if (dolphin.gameObject.activeSelf != visible) dolphin.gameObject.SetActive(visible);
            if (!visible) continue;
            float t = phase / 2.8f;
            var forward = Quaternion.Euler(0, i % 2 == 0 ? 28 : -35, 0);
            dolphin.position = locations[i] + forward * new Vector3(0, -1.6f + 6f * Mathf.Sin(Mathf.PI * t), (t - 0.5f) * 13);
            dolphin.rotation = forward * Quaternion.Euler(Mathf.Lerp(-50, 55, t), 0, 0);
        }
    }
    private void OnDestroy()
    {
        foreach (var mat in materials) if (mat != null) Destroy(mat);
        foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
    }
}
