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

    private void Start()
    {
        if (NetworkConnection.IsQuestClient)
            ApplyPose();
    }

    private void Update()
    {
        bool quest = NetworkConnection.IsQuestClient;
        var controller = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool pressed = quest && controller.TryGetFeatureValue(CommonUsages.secondaryButton, out bool button) && button;
        if ((pressed && !wasPressed) || (!quest && desktopPilot && Input.GetKeyDown(KeyCode.F3)))
            ToggleFpv();
        wasPressed = pressed;
    }
}
