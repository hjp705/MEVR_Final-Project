using System.Net.Sockets;
using System.Text;
using UnityEngine;

public class BirdRadarSender : MonoBehaviour
{
    [Header("樹莓派網路設定")]
    public string rpiIP = "192.168.222.222";
    public int rpiPort = 5006;

    [Header("場景物件參考")]
    public Transform birdTransform;
    public Transform planeTransform;

    private UdpClient udpClient;
    private float timer;

    void Start()
    {
        udpClient = new UdpClient();
    }

    void Update()
    {
        if (birdTransform == null || planeTransform == null) return;

        timer += Time.deltaTime;
        if (timer < 0.05f) return;

        Vector3 localPos = birdTransform.InverseTransformPoint(planeTransform.position);
        float relAngle = Mathf.Atan2(localPos.x, localPos.z) * Mathf.Rad2Deg;
        float horizontalDist = new Vector2(localPos.x, localPos.z).magnitude;
        float altDiff = planeTransform.position.y - birdTransform.position.y;

        float safeAngle = float.IsNaN(relAngle) ? 0f : relAngle;
        float safeDist = float.IsNaN(horizontalDist) ? 0f : horizontalDist;
        float safeAlt = float.IsNaN(altDiff) ? 0f : altDiff;

        string json = "{\"rel_angle\":" + safeAngle.ToString("0.0") +
                      ",\"distance\":" + safeDist.ToString("0.0") +
                      ",\"alt_diff\":" + safeAlt.ToString("0.0") + "}";

        byte[] bytes = Encoding.UTF8.GetBytes(json);
        udpClient.Send(bytes, bytes.Length, rpiIP, rpiPort);
        Debug.Log("[Radar] " + json + " -> " + rpiIP + ":" + rpiPort);

        timer = 0f;
    }

    void OnDestroy()
    {
        udpClient?.Close();
    }
}