using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(AirplaneController))]
public sealed class FarmPropellerLoad : MonoBehaviour
{
    [SerializeField, Min(0f)] private float staticThrust = 470f;
    [SerializeField, Min(0.1f)] private float zeroThrustSpeed = 22f;
    private Rigidbody body;
    private AirplaneController airplane;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        airplane = GetComponent<AirplaneController>();
    }

    private void FixedUpdate()
    {
        if (body.isKinematic || !airplane.isActiveAndEnabled)
            return;

        float forwardSpeed = Vector3.Dot(body.linearVelocity, transform.forward);
        float propellerLoad = Mathf.InverseLerp(zeroThrustSpeed * 0.55f, zeroThrustSpeed, forwardSpeed);
        body.AddForce(-transform.forward * (staticThrust * airplane.AppliedThrottle * propellerLoad));
    }
}
