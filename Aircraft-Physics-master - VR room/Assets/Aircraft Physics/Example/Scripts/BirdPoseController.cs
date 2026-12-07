using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

[Serializable]
public class PoseControlData
{
    public bool is_locked;      // 是否已完成「張開 -> 抱胸」兩次解鎖
    public float turn;
    public float pitch;
    public float target_speed;
    public float flap_hz;
    public bool is_hugging;
}

public class BirdPoseController : MonoBehaviour
{
    [Header("UDP 網路接收設定")]
    public int listenPort = 5005;

    [Header("小鳥飛行與漸進加減速設定")]
    public bool invertTurn = true;
    public float baseSpeed = 12f;           // 基礎巡航速度
    public float accelerationRate = 1.8f;   // 漸進加速率（每秒）
    public float decelerationRate = 1.0f;   // 漸進減速率（空氣阻力回落）
    public float turnSpeed = 55f;
    public float pitchResponseSpeed = 3.5f;
    public float maxClimbAngle = 18f;       // 向上仰起最大角度
    public float maxDiveAngle = 20f;        // 向下俯衝最大角度
    public float bankAngle = 28f;
    public float smoothFactor = 8f;

    [Header("高度防穿地設定")]
    public float startAltitude = 25f;
    public float minAltitude = 2.0f;

    private UdpClient udpClient;
    private Thread receiveThread;
    private volatile bool isRunning = false;

    // 預設 false：抱兩次解鎖前停在原地待機
    private volatile bool isUnlocked = false;
    private float targetTurn = 0f;
    private float targetPitch = 0f;
    private float targetSpeedMult = 1f;
    private float receivedFlapHz = 0f;
    private bool receivedIsHugging = false;

    private float currentTurn = 0f;
    private float currentPitch = 0f;
    private float currentSpeedMult = 0f;    // 從 0 開始漸進加速起飛
    private float currentPitchAngle = 0f;
    private float currentYawAngle = 0f;

    private BirdVisualModel visualModel;

    void Start()
    {
        visualModel = GetComponent<BirdVisualModel>();

        Vector3 pos = transform.position;
        if (pos.y < startAltitude)
        {
            pos.y = startAltitude;
            transform.position = pos;
        }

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
                    isUnlocked = parsed.is_locked;
                    targetTurn = parsed.turn;
                    targetPitch = parsed.pitch;
                    targetSpeedMult = parsed.target_speed > 0f ? parsed.target_speed : 1f;
                    receivedFlapHz = parsed.flap_hz;
                    receivedIsHugging = parsed.is_hugging;
                }
            }
            catch (SocketException) { }
            catch (Exception e)
            {
                Debug.LogWarning($"[BirdPose] 封包解析異常: {e.Message}");
            }
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;

        // 1. 尚未「張開 -> 抱胸」兩次解鎖前：停在原地輕拍翅膀待機，不往前飛
        if (!isUnlocked)
        {
            currentSpeedMult = 0f;
            if (visualModel != null)
            {
                visualModel.UpdateWingState(0.8f, 0f, false);
            }
            return;
        }

        // 2. 已解鎖：漸進加速 / 漸進減速（解鎖瞬間從 0 漸漸加速起飛）
        float rate = (targetSpeedMult > currentSpeedMult) ? accelerationRate : decelerationRate;
        currentSpeedMult = Mathf.MoveTowards(currentSpeedMult, targetSpeedMult, rate * dt);

        float t = dt * smoothFactor;
        float rawTurn = invertTurn ? -targetTurn : targetTurn;
        currentTurn = Mathf.Lerp(currentTurn, rawTurn, t);
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, t);

        // 3. 計算偏航與俯仰角
        currentYawAngle += currentTurn * turnSpeed * dt;

        float desiredPitchAngle = 0f;
        if (currentPitch > 0.05f)
            desiredPitchAngle = -currentPitch * maxClimbAngle;
        else if (currentPitch < -0.05f)
            desiredPitchAngle = -currentPitch * maxDiveAngle;

        currentPitchAngle = Mathf.Lerp(currentPitchAngle, desiredPitchAngle, dt * pitchResponseSpeed);

        float targetRoll = -currentTurn * bankAngle;
        transform.rotation = Quaternion.Euler(currentPitchAngle, currentYawAngle, targetRoll);

        // 4. 沿著正前方移動
        float finalSpeed = baseSpeed * currentSpeedMult;
        transform.position += transform.forward * finalSpeed * dt;

        // 5. 最低高度防穿地
        if (transform.position.y < minAltitude)
        {
            Vector3 clampedPos = transform.position;
            clampedPos.y = minAltitude;
            transform.position = clampedPos;
            if (currentPitchAngle > 0f) currentPitchAngle = 0f;
        }

        // 6. 呼叫 BirdVisualModel 更新翅膀拍打頻率與抱胸收翅動畫
        if (visualModel != null)
        {
            visualModel.UpdateWingState(currentSpeedMult, receivedFlapHz, receivedIsHugging);
        }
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