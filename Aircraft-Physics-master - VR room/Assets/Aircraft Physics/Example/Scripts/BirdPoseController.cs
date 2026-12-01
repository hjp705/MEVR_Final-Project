using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

[Serializable]
public class PoseControlData
{
    public float turn;   // -1 (左轉) ~ +1 (右轉)
    public float pitch;  // -1 (俯衝) ~ +1 (爬升)
    public float boost;  // 1.0 (滑翔) ~ 2.0 (拍翅/俯衝加速)
}

public class BirdPoseController : MonoBehaviour
{
    [Header("UDP 網路接收設定")]
    public int listenPort = 5005;

    [Header("小鳥飛行參數")]
    public bool invertTurn = true;         // 勾選以反轉左右方向
    public float baseSpeed = 12f;          // 基礎滑翔速度
    public float turnSpeed = 65f;          // 左右轉向角速度 (度/秒)
    public float pitchSpeed = 45f;         // 上下俯仰角速度 (度/秒)
    public float maxPitchAngle = 50f;      // 最大爬升/俯衝限制角度
    public float bankAngle = 35f;          // 轉彎時身體側傾 (Roll) 視覺角度
    public float smoothFactor = 8f;        // 數值平滑插值速度

    private UdpClient udpClient;
    private Thread receiveThread;
    private volatile bool isRunning = false;

    // 執行緒共享的最新控制數值
    private float targetTurn = 0f;
    private float targetPitch = 0f;
    private float targetBoost = 1f;

    // 平滑後的當前控制狀態
    private float currentTurn = 0f;
    private float currentPitch = 0f;
    private float currentBoost = 1f;
    private float currentPitchAngle = 0f;
    private float currentYawAngle = 0f;

    void Start()
    {
        currentYawAngle = transform.eulerAngles.y;
        StartUDPListener();
    }

    private void StartUDPListener()
    {
        try
        {
            udpClient = new UdpClient(listenPort);
            isRunning = true;
            receiveThread = new Thread(ReceiveDataLoop);
            receiveThread.IsBackground = true;
            receiveThread.Start();
            Debug.Log($"[BirdPose] 正在監聽 UDP Port {listenPort}...");
        }
        catch (Exception e)
        {
            Debug.LogError($"[BirdPose] UDP 啟動失敗: {e.Message}");
        }
    }

    private void ReceiveDataLoop()
    {
        IPEndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);
        while (isRunning)
        {
            try
            {
                byte[] data = udpClient.Receive(ref remoteEndPoint);
                string json = Encoding.UTF8.GetString(data);
                PoseControlData parsed = JsonUtility.FromJson<PoseControlData>(json);
                if (parsed != null)
                {
                    targetTurn = parsed.turn;
                    targetPitch = parsed.pitch;
                    targetBoost = parsed.boost;
                }
            }
            catch (SocketException)
            {
                // 關閉 UdpClient 時會觸發，正常結束迴圈
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[BirdPose] 封包解析異常: {e.Message}");
            }
        }
    }

    void Update()
    {
        // 1. 將 30 FPS 的攝影機推論數值平滑插值至遊戲幀率
        float t = Time.deltaTime * smoothFactor;
        currentTurn = Mathf.Lerp(currentTurn, targetTurn, t);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, t);
        currentBoost = Mathf.Lerp(currentBoost, targetBoost, t);

        // 2. 計算偏航 (Yaw) 與俯仰 (Pitch) 角度
        currentYawAngle += currentTurn * turnSpeed * Time.deltaTime;
        currentPitchAngle -= currentPitch * pitchSpeed * Time.deltaTime;
        currentPitchAngle = Mathf.Clamp(currentPitchAngle, -maxPitchAngle, maxPitchAngle);

        // 沒做上下動作時，俯仰角緩慢回正水平
        if (Mathf.Abs(currentPitch) < 0.05f)
        {
            currentPitchAngle = Mathf.Lerp(currentPitchAngle, 0f, Time.deltaTime * 1.5f);
        }

        // 3. 轉彎時加入自然的翅膀側傾 (Roll) 視覺效果
        float targetRoll = -currentTurn * bankAngle;
        transform.rotation = Quaternion.Euler(currentPitchAngle, currentYawAngle, targetRoll);

        // 4. 沿著小鳥正前方移動
        float finalSpeed = baseSpeed * currentBoost;
        transform.position += transform.forward * finalSpeed * Time.deltaTime;

        // 5. 連動翅膀拍打速度
        // 在 BirdPoseController.cs 的 Update() 結尾加入：
        var visual = GetComponent<BirdVisualModel>();
        if (visual != null) visual.SetBoostMultiplier(currentBoost);
    }

    void OnDestroy()
    {
        isRunning = false;
        udpClient?.Close();
        if (receiveThread != null && receiveThread.IsAlive)
        {
            receiveThread.Abort();
        }
    }
}