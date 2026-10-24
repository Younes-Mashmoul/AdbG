// ControlChannel.cs
using System;
using System.IO;
using System.Net.Sockets;

namespace adbG
{
    // پروتکل scrcpy v3 برای ارسال دستورات کنترلی
    public class ControlChannel : IDisposable
    {
        private readonly NetworkStream _stream;
        private readonly object _lock = new();

        // نسبت تبدیل مختصات PictureBox به مختصات واقعی دستگاه
        public int DeviceWidth { get; set; }
        public int DeviceHeight { get; set; }

        public ControlChannel(NetworkStream stream)
        {
            _stream = stream;
        }

        // ارسال لمس (touch down/up/move)
        public void SendTouch(TouchAction action, float x, float y, int displayW, int displayH)
        {
            if (DeviceWidth == 0 || DeviceHeight == 0) return;

            // تبدیل مختصات PictureBox به مختصات دستگاه
            float rx = x / displayW * DeviceWidth;
            float ry = y / displayH * DeviceHeight;

            // scrcpy touch message: 28 bytes
            var msg = new byte[28];
            msg[0] = 0x02; // INJECT_TOUCH_EVENT

            msg[1] = action switch
            {
                TouchAction.Down => 0x00,  // ACTION_DOWN
                TouchAction.Up => 0x01,    // ACTION_UP
                TouchAction.Move => 0x02,  // ACTION_MOVE
                _ => 0x00
            };

            // pointer id: 8 bytes (long)
            // 0x000000000000FFFF = finger 0
            msg[2] = 0; msg[3] = 0; msg[4] = 0; msg[5] = 0;
            msg[6] = 0; msg[7] = 0; msg[8] = 0xFF; msg[9] = 0xFF;

            // x position: 4 bytes (int)
            int ix = (int)rx;
            msg[10] = (byte)(ix >> 24); msg[11] = (byte)(ix >> 16);
            msg[12] = (byte)(ix >> 8); msg[13] = (byte)ix;

            // y position: 4 bytes (int)
            int iy = (int)ry;
            msg[14] = (byte)(iy >> 24); msg[15] = (byte)(iy >> 16);
            msg[16] = (byte)(iy >> 8); msg[17] = (byte)iy;

            // screen width: 2 bytes
            msg[18] = (byte)(DeviceWidth >> 8); msg[19] = (byte)DeviceWidth;

            // screen height: 2 bytes
            msg[20] = (byte)(DeviceHeight >> 8); msg[21] = (byte)DeviceHeight;

            // pressure: 2 bytes (0xFFFF = full)
            msg[22] = action == TouchAction.Up ? (byte)0 : (byte)0xFF;
            msg[23] = action == TouchAction.Up ? (byte)0 : (byte)0xFF;

            // action button: 4 bytes
            msg[24] = 0; msg[25] = 0; msg[26] = 0; msg[27] = 0x01;

            Send(msg);
        }

        // ارسال دکمه Back
        public void SendBack() => SendKeycode(4);

        // ارسال دکمه Home
        public void SendHome() => SendKeycode(3);

        // ارسال دکمه Recents
        public void SendRecents() => SendKeycode(187);

        private void SendKeycode(int keycode)
        {
            // INJECT_KEYCODE: 14 bytes
            var msg = new byte[14];
            msg[0] = 0x00; // INJECT_KEYCODE
            msg[1] = 0x00; // ACTION_DOWN
            msg[2] = (byte)(keycode >> 24); msg[3] = (byte)(keycode >> 16);
            msg[4] = (byte)(keycode >> 8); msg[5] = (byte)keycode;
            // repeat: 4 bytes = 0
            // metastate: 4 bytes = 0
            Send(msg);

            // ACTION_UP
            msg[1] = 0x01;
            Send(msg);
        }

        private void Send(byte[] data)
        {
            lock (_lock)
            {
                try { _stream.Write(data, 0, data.Length); }
                catch { /* اتصال قطع شده */ }
            }
        }

        public void Dispose() => _stream?.Dispose();
    }

    public enum TouchAction { Down, Up, Move }
}
