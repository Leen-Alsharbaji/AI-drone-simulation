using UnityEngine;
using System.Net.Sockets;
using System;
using System.Text;
using System.Collections;
using System.Collections.Generic;

public class HostileDetection : MonoBehaviour
{
    public Camera cam;
    private TcpClient client;
    private NetworkStream stream;
    private Texture2D screenTexture;
    public float sendInterval = 0.2f; // Send every 0.2 seconds

    // Store current hostiles for drawing
    private List<Hostile> currentHostiles = new List<Hostile>();

    void Start()
    {
        if (cam == null)
        {
            Debug.LogError("Camera not assigned!");
            enabled = false;
            return;
        }
        client = new TcpClient("127.0.0.1", 9999);
        stream = client.GetStream();
        screenTexture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        StartCoroutine(SendFramesCoroutine());
    }

    IEnumerator SendFramesCoroutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(sendInterval);

            // Capture camera view
            RenderTexture rt = new RenderTexture(Screen.width, Screen.height, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            screenTexture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            screenTexture.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release();

            byte[] imgBytes = screenTexture.EncodeToJPG();

            // Send frame to Python (4 bytes for length, big-endian)
            byte[] length = BitConverter.GetBytes(imgBytes.Length);
            if (BitConverter.IsLittleEndian)
                Array.Reverse(length);
            try
            {
                stream.Write(length, 0, 4);
                stream.Write(imgBytes, 0, imgBytes.Length);

                // Receive detection results (4 bytes for length, big-endian)
                byte[] lenBytes = new byte[4];
                ReadFull(stream, lenBytes, 4);
                if (BitConverter.IsLittleEndian)
                    Array.Reverse(lenBytes);
                int responseLength = BitConverter.ToInt32(lenBytes, 0);

                byte[] buffer = new byte[responseLength];
                ReadFull(stream, buffer, responseLength);
                string response = Encoding.UTF8.GetString(buffer);

                Debug.Log("Detected Hostiles: " + response);
 
                // Parse JSON and update bounding boxes
                try
                {
                    var hostiles = JsonUtilityWrapper.FromJsonArray(response);
                    currentHostiles = new List<Hostile>(hostiles);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Failed to parse hostiles JSON: " + e.Message);
                    currentHostiles.Clear();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("Communication error: " + ex.Message);
                break;
            }
        }
    }

    // Helper to ensure full buffer is read
    private void ReadFull(NetworkStream stream, byte[] buffer, int size)
    {
        int totalRead = 0;
        while (totalRead < size)
        {
            int read = stream.Read(buffer, totalRead, size - totalRead);
            if (read == 0)
                throw new Exception("Disconnected");
            totalRead += read;
        }
    }

    void OnApplicationQuit()
    {
        if (stream != null) stream.Close();
        if (client != null) client.Close();
    }

    // Draw bounding boxes in OnGUI
    void OnGUI()
    {
        GUI.color = Color.red;
        foreach (var hostile in currentHostiles)
        {
            GUI.DrawTexture(new Rect(hostile.x1, hostile.y1, hostile.x2 - hostile.x1, 2), Texture2D.whiteTexture); // Top
            GUI.DrawTexture(new Rect(hostile.x1, hostile.y2, hostile.x2 - hostile.x1, 2), Texture2D.whiteTexture); // Bottom
            GUI.DrawTexture(new Rect(hostile.x1, hostile.y1, 2, hostile.y2 - hostile.y1), Texture2D.whiteTexture); // Left
            GUI.DrawTexture(new Rect(hostile.x2, hostile.y1, 2, hostile.y2 - hostile.y1), Texture2D.whiteTexture); // Right
        }
    }
}

[Serializable]
public class Hostile
{
    public int x1, y1, x2, y2;
    public float conf;
}

public static class JsonUtilityWrapper
{
    public static Hostile[] FromJsonArray(string json)
    {
        string newJson = "{\"hostiles\":" + json + "}";
        HostileArrayWrapper wrapper = JsonUtility.FromJson<HostileArrayWrapper>(newJson);
        return wrapper.hostiles;
    }
    [Serializable]
    private class HostileArrayWrapper { public Hostile[] hostiles; }
}
