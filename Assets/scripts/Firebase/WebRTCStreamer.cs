using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.WebRTC;
using Firebase.Database;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Listens for teacher view requests via Firebase RTDB.
/// Uses a separate "shadow" camera that mirrors LeftEye so the phone screen keeps rendering normally.
/// Persists across scene changes (DontDestroyOnLoad).
/// </summary>
public class WebRTCStreamer : MonoBehaviour
{
    public static WebRTCStreamer Instance { get; private set; }

    [Header("Stream Settings")]
    public int width = 640;
    public int height = 360;

    [Header("Bandwidth cap (lag control)")]
    [Tooltip("Maximum bitrate the video encoder will target, in kilobits per second. " +
             "Without a cap, WebRTC ramps up toward ~2000 kbps which can choke a weak " +
             "phone GPU / weak WiFi / the free openrelay TURN server → laggy stream. " +
             "500 kbps is a good default for 640x360 over school WiFi.")]
    public int maxBitrateKbps = 500;
    [Tooltip("Maximum framerate the encoder will emit. Lower = smoother playback under " +
             "constrained bandwidth. 15 fps is enough for supervising a cooking session.")]
    public uint maxFramerate = 15;

    RTCPeerConnection pc;
    VideoStreamTrack videoTrack;
    RenderTexture renderTexture;
    Camera streamCamera;        // our shadow camera that renders to texture

    // Objects on this layer are HIDDEN from the WebRTC stream (culled by the shadow camera)
    // but still visible to the player's eye cameras. Used for high-motion decorative FX
    // (stove flame particles) that spiked the encoder bitrate → laggy stream.
    public const int WebRTCHiddenLayer = 29;
    Camera trackedCamera;       // the LeftEye / main camera we follow
    DatabaseReference streamRef;
    string currentStudentId;
    bool streaming = false;
    Coroutine webrtcUpdateRoutine;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (streamRef != null)
            streamRef.Child("request").ValueChanged -= OnRequestChanged;
        StopStream();
    }

    void Start()
    {
        try { TryStart(); }
        catch (System.Exception ex) { Debug.LogError($"[WebRTC] Start: {ex.Message}"); }
    }

    void TryStart()
    {
        if (FirebaseManager.Instance == null || !FirebaseManager.Instance.IsReady)
        {
            FirebaseManager.OnReady += OnFirebaseReady;
            return;
        }
        OnFirebaseReady();
    }

    void OnFirebaseReady()
    {
        FirebaseManager.OnReady -= OnFirebaseReady;
        if (AuthManager.CurrentStudent == null) return;
        currentStudentId = AuthManager.CurrentStudent.Uid;
        ListenForRequest();
    }

    void ListenForRequest()
    {
        var db = FirebaseDatabase.DefaultInstance.RootReference;
        streamRef = db.Child("streams").Child(currentStudentId);
        streamRef.Child("request").ValueChanged += OnRequestChanged;
        Debug.Log($"[WebRTC] Listening on /streams/{currentStudentId}/request");
    }

    void OnRequestChanged(object sender, ValueChangedEventArgs args)
    {
        if (args.DatabaseError != null) { Debug.LogError(args.DatabaseError); return; }
        if (!args.Snapshot.Exists || args.Snapshot.Value == null)
        {
            if (streaming) StopStream();
            return;
        }
        Debug.Log("[WebRTC] View request received");
        StartCoroutine(StartStreamCoroutine());
    }

    // Called when ANY scene loads
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Re-bind to new scene's camera
        TrackNewCamera();
    }

    Camera FindLeftEyeCamera()
    {
        var rig = GameObject.Find("CameraRig");
        if (rig != null)
        {
            var leftEye = rig.transform.Find("LeftEye");
            if (leftEye != null) return leftEye.GetComponent<Camera>();
        }
        return Camera.main;
    }

    void TrackNewCamera()
    {
        if (!streaming) return;
        var newCam = FindLeftEyeCamera();
        if (newCam == null)
        {
            Debug.LogWarning("[WebRTC] No camera in new scene");
            trackedCamera = null;
            return;
        }
        trackedCamera = newCam;

        // Update streamCamera to match new camera's settings
        if (streamCamera != null && trackedCamera != null)
        {
            streamCamera.fieldOfView = trackedCamera.fieldOfView;
            streamCamera.nearClipPlane = trackedCamera.nearClipPlane;
            streamCamera.farClipPlane = trackedCamera.farClipPlane;
            // Copy the tracked camera's mask, then strip WebRTCHiddenLayer (stove flame etc.)
            // — those particles are heavy for the video encoder and cause teacher-side lag.
            streamCamera.cullingMask = trackedCamera.cullingMask & ~(1 << WebRTCHiddenLayer);
        }
        Debug.Log($"[WebRTC] Tracking camera: {trackedCamera.name}");
    }

    void EnsureWebRTCUpdate()
    {
        if (webrtcUpdateRoutine == null)
            webrtcUpdateRoutine = StartCoroutine(WebRTC.Update());
    }

    void ApplyBandwidthCap(RTCRtpSender sender)
    {
        if (sender == null) return;
        var p = sender.GetParameters();
        if (p == null || p.encodings == null || p.encodings.Length == 0) return;
        // Cap the primary encoding's target bitrate + framerate. WebRTC ramps up toward
        // maxBitrate as network allows; capping it keeps encoder cost + relay load sane.
        p.encodings[0].maxBitrate = (ulong)(maxBitrateKbps * 1000);   // ulong bits/second
        p.encodings[0].maxFramerate = maxFramerate;
        var err = sender.SetParameters(p);
        if (err.errorType != RTCErrorType.None)
            Debug.LogWarning($"[WebRTC] SetParameters warning: {err.errorType} {err.message}");
        else
            Debug.Log($"[WebRTC] Bandwidth cap applied: {maxBitrateKbps} kbps @ {maxFramerate} fps");
    }

    void EnsureStreamCamera()
    {
        if (streamCamera != null) return;

        var camGO = new GameObject("WebRTC_StreamCamera");
        camGO.transform.SetParent(transform, false);
        streamCamera = camGO.AddComponent<Camera>();
        streamCamera.clearFlags = CameraClearFlags.Skybox;
        streamCamera.backgroundColor = new Color(0, 0, 0);
        streamCamera.depth = -100;   // render before others
        // Everything EXCEPT the WebRTC-hidden layer (heavy-motion FX like the stove flame).
        streamCamera.cullingMask = ~(1 << WebRTCHiddenLayer);
        streamCamera.targetTexture = renderTexture;
        // Rendered MANUALLY in LateUpdate at maxFramerate (see RenderStreamFrame), not every
        // frame: the encoder only sends maxFramerate fps, so drawing the whole scene a third
        // time at the game's 60 fps just stole phone GPU from the two eye cameras.
        streamCamera.enabled = false;
        streamCamera.allowMSAA = false;
        streamCamera.allowHDR = false;
        streamCamera.useOcclusionCulling = false;
    }

    float nextStreamRender;

    void RenderStreamFrame()
    {
        if (streamCamera == null || renderTexture == null) return;
        float interval = 1f / Mathf.Max(1f, maxFramerate);
        if (Time.unscaledTime < nextStreamRender) return;
        // Keep a steady cadence, but don't try to "catch up" after a long hitch.
        nextStreamRender = Mathf.Max(nextStreamRender + interval, Time.unscaledTime);
        streamCamera.Render();
    }

    void LateUpdate()
    {
        if (!streaming) return;
        if (trackedCamera == null)
        {
            TrackNewCamera();
            return;
        }
        // Match transform every frame
        if (streamCamera != null)
        {
            streamCamera.transform.position = trackedCamera.transform.position;
            streamCamera.transform.rotation = trackedCamera.transform.rotation;
            RenderStreamFrame();
        }
    }

    IEnumerator StartStreamCoroutine()
    {
        if (streaming) yield break;
        streaming = true;
        EnsureWebRTCUpdate();

        // Find camera to track
        TrackNewCamera();
        if (trackedCamera == null)
        {
            Debug.LogError("[WebRTC] No camera to stream");
            streaming = false;
            yield break;
        }

        // Create render texture + shadow camera (doesn't override LeftEye's target)
        renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.BGRA32);
        renderTexture.Create();
        EnsureStreamCamera();
        streamCamera.targetTexture = renderTexture;
        streamCamera.fieldOfView = trackedCamera.fieldOfView;

        // Configure WebRTC
        var config = new RTCConfiguration
        {
            iceServers = new[]
            {
                new RTCIceServer { urls = new[] { "stun:stun.l.google.com:19302" } },
                new RTCIceServer { urls = new[] { "stun:stun1.l.google.com:19302" } },
                new RTCIceServer {
                    urls = new[] { "turn:openrelay.metered.ca:80", "turn:openrelay.metered.ca:443" },
                    username = "openrelayproject",
                    credential = "openrelayproject"
                },
            }
        };
        pc = new RTCPeerConnection(ref config);
        videoTrack = new VideoStreamTrack(renderTexture);
        var sender = pc.AddTrack(videoTrack);

        // Cap sender bitrate + framerate. Without this the encoder targets ~2 Mbps and
        // spikes on any scene motion → visible lag through the free public TURN relay.
        ApplyBandwidthCap(sender);

        pc.OnIceCandidate = (candidate) =>
        {
            var data = new Dictionary<string, object>
            {
                { "candidate", candidate.Candidate },
                { "sdpMid", candidate.SdpMid },
                { "sdpMLineIndex", candidate.SdpMLineIndex ?? 0 },
            };
            var key = streamRef.Child("ice/student").Push().Key;
            streamRef.Child("ice/student").Child(key).SetValueAsync(data);
        };
        pc.OnConnectionStateChange = (state) =>
        {
            Debug.Log($"[WebRTC] State: {state}");
            if (state == RTCPeerConnectionState.Failed) StopStream();
        };

        streamRef.Child("answer").ValueChanged += OnAnswerReceived;
        streamRef.Child("ice/teacher").ChildAdded += OnTeacherIceAdded;

        var offerOp = pc.CreateOffer();
        yield return offerOp;
        if (offerOp.IsError) { Debug.LogError("[WebRTC] CreateOffer failed"); StopStream(); yield break; }

        var offerDesc = offerOp.Desc;
        var setLocalOp = pc.SetLocalDescription(ref offerDesc);
        yield return setLocalOp;

        var offerData = new Dictionary<string, object>
        {
            { "sdp", offerDesc.sdp },
            { "type", "offer" },
        };
        streamRef.Child("offer").SetValueAsync(offerData);
        streamRef.Child("status").SetValueAsync("streaming");
        Debug.Log("[WebRTC] Offer sent");
    }

    void OnAnswerReceived(object sender, ValueChangedEventArgs args)
    {
        if (args.DatabaseError != null || !args.Snapshot.Exists) return;
        var dict = args.Snapshot.Value as Dictionary<string, object>;
        if (dict == null) return;
        string sdp = dict["sdp"] as string;
        if (string.IsNullOrEmpty(sdp)) return;
        StartCoroutine(SetRemoteAnswer(sdp));
    }

    IEnumerator SetRemoteAnswer(string sdp)
    {
        var desc = new RTCSessionDescription { type = RTCSdpType.Answer, sdp = sdp };
        var op = pc.SetRemoteDescription(ref desc);
        yield return op;
        Debug.Log("[WebRTC] Answer set");
    }

    void OnTeacherIceAdded(object sender, ChildChangedEventArgs args)
    {
        if (args.DatabaseError != null || !args.Snapshot.Exists) return;
        var dict = args.Snapshot.Value as Dictionary<string, object>;
        if (dict == null) return;
        string cand = dict["candidate"] as string;
        string mid = dict.ContainsKey("sdpMid") ? dict["sdpMid"] as string : null;
        int mLine = 0;
        if (dict.ContainsKey("sdpMLineIndex"))
            int.TryParse(dict["sdpMLineIndex"]?.ToString(), out mLine);

        var init = new RTCIceCandidateInit { candidate = cand, sdpMid = mid, sdpMLineIndex = mLine };
        try { pc.AddIceCandidate(new RTCIceCandidate(init)); }
        catch (System.Exception ex) { Debug.LogWarning($"[WebRTC] ICE: {ex.Message}"); }
    }

    public void StopStream()
    {
        if (!streaming) return;
        streaming = false;
        Debug.Log("[WebRTC] Stopping");

        if (streamRef != null)
        {
            streamRef.Child("answer").ValueChanged -= OnAnswerReceived;
            streamRef.Child("ice/teacher").ChildAdded -= OnTeacherIceAdded;
            streamRef.Child("offer").RemoveValueAsync();
            streamRef.Child("answer").RemoveValueAsync();
            streamRef.Child("ice").RemoveValueAsync();
            streamRef.Child("status").SetValueAsync("ended");
        }

        if (videoTrack != null) { videoTrack.Dispose(); videoTrack = null; }
        if (pc != null) { pc.Close(); pc.Dispose(); pc = null; }

        // Disabled + no target: before this, the shadow camera kept rendering the whole scene to
        // the screen every frame after the teacher ended the stream (wasted GPU).
        if (streamCamera != null) { streamCamera.targetTexture = null; streamCamera.enabled = false; }
        if (renderTexture != null) { renderTexture.Release(); Destroy(renderTexture); renderTexture = null; }
    }
}
