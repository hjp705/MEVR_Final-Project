using UnityEngine;
using UnityEngine.XR;

// Keep the desktop available for the bird view while OpenXR renders the headset.
public sealed class BirdDesktopView : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 2.5f, -6f);
    [SerializeField] private Vector3 lookOffset = new Vector3(0f, 0.7f, 3f);

    private GameViewRenderMode previousMode;
    private bool mirrorOverridden;
    private bool initialized;

    private void LateUpdate()
    {
        if (XRSettings.isDeviceActive)
        {
            if (!mirrorOverridden)
            {
                previousMode = XRSettings.gameViewRenderMode;
                mirrorOverridden = true;
            }

            if (XRSettings.gameViewRenderMode != GameViewRenderMode.None)
                XRSettings.gameViewRenderMode = GameViewRenderMode.None;
        }

        if (target == null)
            return;

        var goal = target.position + target.rotation * offset;
        var look = target.position + target.rotation * lookOffset;
        bool smooth = FlightComfortUI.Instance != null && FlightComfortUI.Instance.smoothDesktopCamera;
        float t = initialized && smooth ? 1f - Mathf.Exp(-5f * Time.deltaTime) : 1f;
        transform.position = Vector3.Lerp(transform.position, goal, t);
        var rotation = Quaternion.LookRotation(look - transform.position, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotation, t);
        initialized = true;
    }

    private void OnDisable()
    {
        if (mirrorOverridden)
            XRSettings.gameViewRenderMode = previousMode;
        mirrorOverridden = false;
    }
}
