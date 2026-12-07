using UnityEngine;

[DisallowMultipleComponent]
public sealed class BirdVisualModel : MonoBehaviour
{
    [Header("翅膀動態參數")]
    public float baseFlapHz = 1.8f;      // 平飛基礎拍翅頻率 (次/秒)
    public float maxFlapAngle = 38f;     // 最大拍翅上下擺幅 (度)

    private Transform leftWing;
    private Transform rightWing;
    private float flapPhase;
    private float currentFlapHz;
    private float tuckBlend = 0f;        // 0 = 展翅拍打, 1 = 抱胸收翅俯衝
    private Material previewMaterial;

    private void Awake()
    {
        var rootRenderer = GetComponent<Renderer>();
        if (rootRenderer != null) rootRenderer.enabled = false;

        previewMaterial = new Material(Shader.Find("Standard"));
        var green = new Color(0.16f, 0.76f, 0.35f);
        var teal = new Color(0.06f, 0.49f, 0.48f);
        var yellow = new Color(1f, 0.69f, 0.11f);
        var dark = new Color(0.07f, 0.12f, 0.17f);

        Part("Body", PrimitiveType.Sphere, transform, new Vector3(0, 0, 0), new Vector3(0.84f, 0.65f, 1.32f), green);
        Part("Head", PrimitiveType.Sphere, transform, new Vector3(0, 0.23f, 0.52f), new Vector3(0.57f, 0.58f, 0.58f), green);
        Part("Beak", PrimitiveType.Sphere, transform, new Vector3(0, 0.15f, 0.8f), new Vector3(0.25f, 0.22f, 0.31f), yellow);
        Part("Left Eye", PrimitiveType.Sphere, transform, new Vector3(-0.248f, 0.31f, 0.62f), Vector3.one * 0.09f, dark);
        Part("Right Eye", PrimitiveType.Sphere, transform, new Vector3(0.248f, 0.31f, 0.62f), Vector3.one * 0.09f, dark);
        var tail = Part("Tail", PrimitiveType.Cube, transform, new Vector3(0, -0.05f, -0.76f), new Vector3(0.38f, 0.09f, 0.85f), teal);
        tail.localRotation = Quaternion.Euler(-10f, 0, 0);
        leftWing = Wing("Left Wing", -1, teal, yellow);
        rightWing = Wing("Right Wing", 1, teal, yellow);

        currentFlapHz = baseFlapHz;
    }

    private Transform Wing(string name, int side, Color baseColor, Color tipColor)
    {
        var pivot = new GameObject(name).transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = new Vector3(side * 0.31f, 0.08f, 0.04f);
        Part("Wing", PrimitiveType.Cube, pivot, new Vector3(side * 0.49f, 0, -0.04f), new Vector3(1.08f, 0.11f, 0.62f), baseColor)
            .localRotation = Quaternion.Euler(0, side * 12f, 0);
        Part("Tip", PrimitiveType.Cube, pivot, new Vector3(side * 1.13f, 0, -0.23f), new Vector3(0.52f, 0.08f, 0.38f), tipColor)
            .localRotation = Quaternion.Euler(0, side * 24f, 0);
        return pivot;
    }

    private Transform Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Color color)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        var collider = part.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
            Destroy(collider);
        }
        var renderer = part.GetComponent<Renderer>();
        renderer.sharedMaterial = previewMaterial;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_Color", color);
        renderer.SetPropertyBlock(properties);
        return part.transform;
    }

    /// <summary>
    /// 由 BirdPoseController 每幀呼叫，更新翅膀拍打頻率與收翅俯衝姿態
    /// </summary>
    public void UpdateWingState(float speedMult, float userFlapHz, bool isHugging)
    {
        float dt = Time.deltaTime;

        // 1. 目標拍翅頻率：若正在主動揮手則同步揮手頻率，否則隨飛行速度自動加減速拍打
        float targetHz = (userFlapHz > 1.0f && !isHugging)
            ? userFlapHz * 1.15f
            : baseFlapHz * Mathf.Pow(speedMult, 1.25f);

        currentFlapHz = Mathf.Lerp(currentFlapHz, targetHz, dt * 5f);
        flapPhase = Mathf.Repeat(flapPhase + currentFlapHz * 2f * Mathf.PI * dt, 2f * Mathf.PI);

        // 2. 抱胸俯衝時平滑收攏翅膀向後貼齊身體
        float targetTuck = isHugging ? 1f : 0f;
        tuckBlend = Mathf.Lerp(tuckBlend, targetTuck, dt * 8f);

        float flapAngle = maxFlapAngle * Mathf.Sin(flapPhase) * (1f - tuckBlend);
        float sweepBackY = 55f * tuckBlend;   // 收翅時翅膀往後折 55 度
        float tuckDownZ = 18f * tuckBlend;    // 收翅時微微向下貼緊

        leftWing.localRotation = Quaternion.Euler(0f, -sweepBackY, -flapAngle + tuckDownZ);
        rightWing.localRotation = Quaternion.Euler(0f, sweepBackY, flapAngle - tuckDownZ);
    }

    private void OnDestroy()
    {
        if (previewMaterial != null) Destroy(previewMaterial);
    }
}