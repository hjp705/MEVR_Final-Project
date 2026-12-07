using UnityEngine;
using UnityEngine.XR;
using Unity.XR.CoreUtils;

public sealed class FieldOperatorView : MonoBehaviour
{
    public XROrigin origin;
    public Transform operatorStation;
    public Transform fpvMount;
    public Camera birdCamera;
    public bool IsFpv { get; private set; }

    private bool desktopPilot = true;
    private bool wasPressed;
    private FarmFlightSession farm;
    private int lastViewRevision;
    private bool hasRemoteView;

    public void SetDesktopPilot(bool active)
    {
        desktopPilot = active;
        origin.Camera.enabled = active;
        birdCamera.enabled = !active;
        ApplyPose();
    }

    public void ToggleFpv()
    {
        IsFpv = !IsFpv;
        ApplyPose();
    }

    private void ApplyPose()
    {
        origin.transform.SetParent(IsFpv ? fpvMount : operatorStation, false);
        origin.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        origin.CameraFloorOffsetObject.transform.localPosition = Vector3.zero;
    }

    private void Awake()
    {
        var aircraft = fpvMount.parent;
        if (!aircraft.TryGetComponent(out farm))
            farm = aircraft.gameObject.AddComponent<FarmFlightSession>();
        if (!NetworkConnection.IsQuestClient)
        {
            var bird = FindFirstObjectByType<BirdFlapPreview>();
            if (bird && !bird.GetComponent<FarmBirdSteering>())
                bird.gameObject.AddComponent<FarmBirdSteering>();
        }
    }

    private void Start()
    {
        if (NetworkConnection.IsQuestClient)
            ApplyPose();
    }

    private void Update()
    {
        bool quest = NetworkConnection.IsQuestClient;
        if (quest)
        {
            var connection = NetworkConnection.Instance;
            if (connection != null && connection.HasRemoteFarmState)
            {
                int revision = connection.RemoteFarmViewRevision;
                if (!hasRemoteView)
                {
                    IsFpv = (revision & 1) != 0;
                    ApplyPose();
                }
                else if (((revision - lastViewRevision) & 1) != 0)
                    ToggleFpv();
                lastViewRevision = revision;
                hasRemoteView = true;
            }
            else
                hasRemoteView = false;
        }
        else if (farm && farm.ViewRevision != lastViewRevision)
        {
            if (((farm.ViewRevision - lastViewRevision) & 1) != 0)
                ToggleFpv();
            lastViewRevision = farm.ViewRevision;
        }
        var controller = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool pressed = quest && controller.TryGetFeatureValue(CommonUsages.secondaryButton, out bool button) && button;
        if ((pressed && !wasPressed) || (!quest && desktopPilot && Input.GetKeyDown(KeyCode.F3)))
            ToggleFpv();
        wasPressed = pressed;
    }
}
