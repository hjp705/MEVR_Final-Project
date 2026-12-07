using System.Reflection;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class BirdPoseDisplay : MonoBehaviour
{
    [Header("翅膀與顯示設定")]
    [SerializeField] private float baseFlapSpeed = 2.5f;
    [SerializeField] private float maxWingAngle = 35f;
    [SerializeField] private bool hideHostMeshRenderer = true;

    private Transform birdRoot;
    private Transform leftWingPivot;
    private Transform rightWingPivot;
    private Material birdMaterial;
    private float flapPhase;

    // 選擇性連結 BirdPose.zip 中可能掛在同一物件的腳本
    private Component birdController;
    private Component poseReceiver;
    private FieldInfo isConnectedField;
    private PropertyInfo isConnectedProp;

    private void Awake()
    {
        if (hideHostMeshRenderer)
        {
            var hostRenderer = GetComponent<Renderer>();
            if (hostRenderer != null)
            {
                hostRenderer.enabled = false;
            }
        }

        BuildBirdVisual();
        CacheOptionalPoseComponents();
    }

    private void CacheOptionalPoseComponents()
    {
        birdController = GetComponent("BirdController");
        poseReceiver = GetComponent("PoseReceiver");

        if (poseReceiver != null)
        {
            var type = poseReceiver.GetType();
            isConnectedField = type.GetField("isConnected", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            isConnectedProp = type.GetProperty("IsConnected", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                          ?? type.GetProperty("isConnected", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        }
    }

    private void BuildBirdVisual()
    {
        var holder = new GameObject("BirdPoseVisualMesh");
        birdRoot = holder.transform;
        birdRoot.SetParent(transform, false);
        birdRoot.localPosition = Vector3.zero;
        birdRoot.localRotation = Quaternion.identity;

        birdMaterial = new Material(Shader.Find("Standard"));

        Color bodyGreen = new Color(0.18f, 0.72f, 0.38f);
        Color wingTeal = new Color(0.08f, 0.48f, 0.52f);
        Color beakGold = new Color(1.0f, 0.72f, 0.14f);
        Color eyeDark = new Color(0.08f, 0.10f, 0.14f);

        CreatePart("Body", PrimitiveType.Sphere, birdRoot,
            new Vector3(0f, 0f, 0f),
            new Vector3(0.82f, 0.64f, 1.28f),
            bodyGreen);

        CreatePart("Head", PrimitiveType.Sphere, birdRoot,
            new Vector3(0f, 0.24f, 0.50f),
            new Vector3(0.55f, 0.55f, 0.56f),
            bodyGreen);

        CreatePart("Beak", PrimitiveType.Sphere, birdRoot,
            new Vector3(0f, 0.16f, 0.78f),
            new Vector3(0.24f, 0.20f, 0.30f),
            beakGold);

        CreatePart("LeftEye", PrimitiveType.Sphere, birdRoot,
            new Vector3(-0.23f, 0.30f, 0.60f),
            Vector3.one * 0.085f,
            eyeDark);

        CreatePart("RightEye", PrimitiveType.Sphere, birdRoot,
            new Vector3(0.23f, 0.30f, 0.60f),
            Vector3.one * 0.085f,
            eyeDark);

        Transform tail = CreatePart("Tail", PrimitiveType.Cube, birdRoot,
            new Vector3(0f, -0.04f, -0.74f),
            new Vector3(0.36f, 0.08f, 0.80f),
            wingTeal);
        tail.localRotation = Quaternion.Euler(-8f, 0f, 0f);

        leftWingPivot = CreateWing("LeftWingPivot", -1, wingTeal, beakGold);
        rightWingPivot = CreateWing("RightWingPivot", 1, wingTeal, beakGold);
    }

    private Transform CreateWing(string pivotName, int side, Color wingColor, Color tipColor)
    {
        var pivot = new GameObject(pivotName).transform;
        pivot.SetParent(birdRoot, false);
        pivot.localPosition = new Vector3(side * 0.30f, 0.08f, 0.04f);

        Transform mainWing = CreatePart("WingBlade", PrimitiveType.Cube, pivot,
            new Vector3(side * 0.48f, 0f, -0.03f),
            new Vector3(1.05f, 0.10f, 0.58f),
            wingColor);
        mainWing.localRotation = Quaternion.Euler(0f, side * 10f, 0f);

        Transform wingTip = CreatePart("WingTip", PrimitiveType.Cube, pivot,
            new Vector3(side * 1.08f, 0f, -0.20f),
            new Vector3(0.48f, 0.08f, 0.36f),
            tipColor);
        wingTip.localRotation = Quaternion.Euler(0f, side * 20f, 0f);

        return pivot;
    }

    private Transform CreatePart(string partName, PrimitiveType primitiveType, Transform parent, Vector3 localPos, Vector3 localScale, Color color)
    {
        GameObject obj = GameObject.CreatePrimitive(primitiveType);
        obj.name = partName;
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = localPos;
        obj.transform.localScale = localScale;

        Collider col = obj.GetComponent<Collider>();
        if (col != null)
        {
            col.enabled = false;
            Destroy(col);
        }

        Renderer rend = obj.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = birdMaterial;
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            rend.SetPropertyBlock(block);
        }

        return obj.transform;
    }

    private float GetActiveFlapMultiplier()
    {
        // 若同物件有 PoseReceiver 且有連線狀態欄位／屬性，斷線時稍微放慢拍翅
        if (poseReceiver != null)
        {
            if (isConnectedField != null && isConnectedField.FieldType == typeof(bool))
            {
                return (bool)isConnectedField.GetValue(poseReceiver) ? 1.2f : 0.6f;
            }
            if (isConnectedProp != null && isConnectedProp.PropertyType == typeof(bool))
            {
                return (bool)isConnectedProp.GetValue(poseReceiver) ? 1.2f : 0.6f;
            }
        }

        return birdController != null ? 1.15f : 1.0f;
    }

    private void Update()
    {
        float speedMult = GetActiveFlapMultiplier();
        float angularVel = baseFlapSpeed * speedMult * 2f * Mathf.PI;
        flapPhase = Mathf.Repeat(flapPhase + angularVel * Time.deltaTime, 2f * Mathf.PI);

        float angle = maxWingAngle * Mathf.Sin(flapPhase);
        if (leftWingPivot != null)
        {
            leftWingPivot.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
        if (rightWingPivot != null)
        {
            rightWingPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void OnDestroy()
    {
        if (birdMaterial != null)
        {
            Destroy(birdMaterial);
        }
    }
}