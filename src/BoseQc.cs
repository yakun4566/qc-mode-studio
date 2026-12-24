using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Reflection;
using System.Globalization;
using System.Windows.Forms;

using System.Linq;
using Microsoft.Win32;

[assembly: AssemblyTitle("QC Mode Studio")]
[assembly: AssemblyProduct("QC Mode Studio")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyInformationalVersion("1.1.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

static class UI
{
    public static bool English = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "zh";
    public static string T(string chinese, string english) { return English ? english : chinese; }
}

// Windows SOCKADDR_BTH (packed). Only use paired Bose QuietComfort 0x4075 devices.
sealed class RfcommEndpoint : EndPoint
{
    readonly SocketAddress address;
    public override AddressFamily AddressFamily { get { return (AddressFamily)32; } }
    public RfcommEndpoint(ulong mac, int channel)
    {
        address = new SocketAddress(AddressFamily, 30);
        for (int i = 0; i < 6; i++) address[2 + i] = (byte)(mac >> (8 * i));
        address[26] = (byte)channel;
    }
    public override SocketAddress Serialize() { return address; }
}

// BMAP Settings.VoicePrompts (1.3). STATUS contains capability bits that SET_GET must omit.
sealed class VoicePrompts
{
    public static readonly string[] Languages = {
        "English (UK)", "English (US)", "Français", "Italiano", "Deutsch", "Español (España)",
        "Español (México)", "Português (Brasil)", "中文（普通话）", "한국어", "Русский", "Polski",
        "עברית", "Türkçe", "Nederlands", "日本語", "粵語", "العربية", "Svenska", "Dansk",
        "Norsk", "Suomi", "हिन्दी"
    };

    public bool Enabled, CanToggle, CanAnnounceBattery, AnnounceBattery;
    public int Language;
    public uint Supported;

    public static VoicePrompts Parse(byte[] status)
    {
        if (status.Length != 5 && status.Length != 7) return null;
        bool battery = status.Length == 7 && (status[5] & 1) != 0;
        return new VoicePrompts {
            Language = status[0] & 31,
            Enabled = (status[0] & 32) != 0,
            CanToggle = (status[0] & 128) != 0,
            Supported = ((uint)status[1] << 24) | ((uint)status[2] << 16) | ((uint)status[3] << 8) | status[4],
            CanAnnounceBattery = battery,
            AnnounceBattery = battery && (status[6] & 1) != 0
        };
    }

    public VoicePrompts Copy() { return (VoicePrompts)MemberwiseClone(); }

    public bool Supports(int id)
    {
        return id >= 0 && id < Languages.Length && (Supported & (1u << id)) != 0;
    }

    public byte[] Payload()
    {
        byte value = (byte)((Enabled ? 32 : 0) | Language);
        return CanAnnounceBattery ? new byte[] { value, (byte)(AnnounceBattery ? 1 : 0) } : new byte[] { value };
    }

    public bool Matches(VoicePrompts other)
    {
        return other != null && Enabled == other.Enabled && Language == other.Language
            && CanAnnounceBattery == other.CanAnnounceBattery && AnnounceBattery == other.AnnounceBattery;
    }

    public void CheckWrite(VoicePrompts original, VoicePrompts live)
    {
        if (original == null || !original.Matches(live) || CanAnnounceBattery != live.CanAnnounceBattery
            || (Enabled != live.Enabled && !live.CanToggle)
            || (Language != live.Language && !live.Supports(Language))
            || (AnnounceBattery != live.AnnounceBattery && !live.CanAnnounceBattery))
            throw new InvalidDataException(UI.T("语音设置已变化或不受支持，请重新读取。", "Voice settings changed or unsupported. Reload the headset."));
    }
}

sealed class Snapshot
{
    public ulong Address;
    public string Firmware;
    public int Channel;
    public int Battery = -1;
    public VoicePrompts Voice;
    public byte[] VoiceStatus;
    public int Current = -1;
    public int Mask = -1;
    public int Flags = -1;
    public int Minimum;
    public readonly byte[][] Slots = new byte[4][];

    public void Parse(byte function, byte[] data)
    {
        switch (function)
        {
            case 2:
                if (data.Length >= 6 && data[0] == 2 && data[1] == 2)
                {
                    Flags = data[5];
                    Minimum = data.Length >= 7 ? data[6] : 0;
                }
                break;
            case 3:
                if (data.Length == 1 && data[0] < 4) Current = data[0];
                break;
            case 6:
                if (data.Length != 47 || data[0] >= 4 || data[42] > 10 || data[46] > 1)
                    throw new InvalidDataException(UI.T("不支持此模式数据格式。", "Unsupported mode data format."));
                Slots[data[0]] = data;
                break;
            case 8:
                if (data.Length == 2 && data[0] == 4 && data[1] < 16) Mask = data[1];
                break;
        }
    }

    public void Check()
    {
        if (string.IsNullOrWhiteSpace(Firmware) || Flags < 0 || Current < 0 || Mask < 0 || Slots.Any(s => s == null))
            throw new InvalidDataException(UI.T("模式数据不完整，无法确认循环列表。", "Incomplete mode data. The cycle could not be verified."));
        foreach (var s in Slots)
            if (s[3] != (s[0] < 2 ? 0 : 1) || s[5] != ((Mask >> s[0]) & 1))
                throw new InvalidDataException(UI.T("模式与按键列表的标记不一致，请重新读取。", "Inconsistent mode flags. Read the headset again."));
    }

    public static readonly string[] Prompts = ("未命名 Quiet Aware Transparent Transparency Masking Comfort Commute Outdoor Workout Home Work Music Focus Relax Flight Airport Driving Training Gym Run Walk Hike Talk Call Whisper Hearing Learn Podcast Audiobook Calm Sleep Meditate Yoga Immersion Stereo Cinema").Split(' ');

    public static string Name(byte[] s)
    {
        string name = Encoding.UTF8.GetString(s, 6, 32).Split('\0')[0].Trim();
        if (name.Length > 0) return name;
        int prompt = s[1] * 256 + s[2];
        if (prompt == 0) return UI.T("空位", "Empty");
        return prompt < Prompts.Length ? Prompts[prompt] : "Mode #" + prompt;
    }

    // A cleared slot can retain the configured flag even when it has no name or prompt.
    public static bool Available(byte[] s)
    {
        return s[0] < 2 || s[1] != 0 || s[2] != 0 || s[6] != 0 || s[5] == 1;
    }

    public Snapshot Draft(int mask)
    {
        var copy = new Snapshot { Address = Address, Firmware = Firmware, Mask = mask, Minimum = Minimum };
        if (Voice != null) copy.Voice = Voice.Copy();
        foreach (var s in Slots) copy.Slots[s[0]] = (byte[])s.Clone();
        return copy;
    }

    public void Edit(int index, int prompt, int strength, bool wind)
    {
        if (index < 2 || index >= Slots.Length || Slots[index][3] != 1 || strength < 0 || strength > 10
            || (prompt != 0 && (prompt < 7 || prompt > 33)))
            throw new InvalidDataException(UI.T("只允许调整自定义模式，降噪范围为 0 到 10。", "Only custom modes can be edited. Use a level from 0 to 10."));
        byte[] s = Slots[index];
        if (prompt != 0)
        {
            s[1] = 0;
            s[2] = (byte)prompt;
            Array.Clear(s, 6, 32);
            Encoding.UTF8.GetBytes(Prompts[prompt], 0, Prompts[prompt].Length, s, 6);
        }
        // The compact firmware stores raw CNC 0 when Wind Block controls noise cancellation.
        s[42] = (byte)(wind ? 0 : 10 - strength);
        s[46] = (byte)(wind ? 1 : 0);
    }

    // 0x4075 returns 47 bytes for ModeConfig but accepts only the 39 writable bytes.
    public static byte[] ModePayload(byte[] s)
    {
        var payload = new byte[39];
        Array.Copy(s, 0, payload, 0, 3);
        Array.Copy(s, 6, payload, 3, 32);
        Array.Copy(s, 42, payload, 35, 3);
        payload[38] = s[46];
        return payload;
    }

    public string SelectionError()
    {
        int count = 0;
        if (Mask < 0 || Mask > 15) return UI.T("无效的循环列表。", "Invalid mode selection.");
        foreach (var s in Slots)
        {
            if ((Mask & (1 << s[0])) == 0) continue;
            if (!Available(s)) return UI.T("请先为空位选择模式名称。", "Choose a name for the new mode first.");
            count++;
        }
        if (count < Math.Max(1, Minimum)) return string.Format(UI.T("请至少选择 {0} 个模式。", "Select at least {0} mode(s)."), Math.Max(1, Minimum));
        return null;
    }

    public bool SameModes(Snapshot other)
    {
        if (Address != other.Address || Firmware != other.Firmware) return false;
        // The firmware manages configured/favorite flags. Verify the mask separately.
        for (int i = 0; i < Slots.Length; i++)
            if (!ModePayload(Slots[i]).SequenceEqual(ModePayload(other.Slots[i]))) return false;
        return true;
    }

    public bool VoiceChanged(Snapshot original)
    {
        return Voice != null && !Voice.Matches(original.Voice);
    }
}

static class BoseQc
{
    static ulong FindDevice()
    {
        const string service = @"SYSTEM\CurrentControlSet\Enum\BTHENUM\{9b26d8c0-a8ed-440b-95b0-c4714a518bcc}_VID&0001009e_PID&4075";
        var found = new HashSet<ulong>();
        using (var key = Registry.LocalMachine.OpenSubKey(service))
        {
            if (key == null) throw new IOException(UI.T("未找到 Bose QC Headphones (4075)，请先通过 Windows 蓝牙配对。", "Pair your QuietComfort Headphones (4075) in Windows Bluetooth settings first."));
            foreach (var id in key.GetSubKeyNames())
            {
                string value = id.Substring(id.LastIndexOf('&') + 1).Split('_')[0];
                ulong mac;
                if (value.Length == 12 && ulong.TryParse(value, System.Globalization.NumberStyles.HexNumber, null, out mac) && mac != 0)
                    found.Add(mac);
            }
        }
        if (found.Count == 0) throw new IOException(UI.T("未找到耳机的蓝牙地址，请检查 Windows 蓝牙连接。", "Headset address unavailable. Check Windows Bluetooth."));
        if (found.Count > 1) throw new IOException(UI.T("发现多台 QC Headphones，无法唯一确定目标。", "Multiple matching headsets are paired. No device selected."));
        return found.Single();
    }

    static void Connect(Socket socket, EndPoint endpoint)
    {
        socket.Blocking = false;
        try { socket.Connect(endpoint); }
        catch (SocketException e)
        {
            if (e.SocketErrorCode != SocketError.WouldBlock) throw;
            var ready = new List<Socket> { socket };
            var failed = new List<Socket> { socket };
            Socket.Select(null, ready, failed, 6000000);
            if (failed.Count != 0)
                throw new SocketException((int)socket.GetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Error));
            if (ready.Count == 0) throw new IOException(UI.T("连接超时，请确认耳机已开机。", "Connection timed out. Check headset power."));
        }
        socket.Blocking = true;
        socket.SendTimeout = 2000;
    }

    static byte[] ReadExactly(Socket socket, int size, Stopwatch timer, bool optionalHeader = false)
    {
        byte[] data = new byte[size];
        for (int pos = 0; pos < size; )
        {
            int left = 4000 - (int)timer.ElapsedMilliseconds;
            if (left <= 0 || !socket.Poll(left * 1000, SelectMode.SelectRead))
            {
                if (optionalHeader && pos == 0) return null;
                throw new IOException(UI.T("等待耳机响应超时。", "Timed out waiting for the headset."));
            }
            int n = socket.Receive(data, pos, size - pos, SocketFlags.None);
            if (n == 0) throw new IOException(UI.T("耳机已断开连接。", "Headset disconnected."));
            pos += n;
        }
        return data;
    }

    // Read optional voice settings last so an unsupported query cannot hide the modes.
    internal static Snapshot ReadModes(Socket socket, ulong mac, int channel)
    {
        var result = new Snapshot { Address = mac, Channel = channel };
        foreach (var request in new[] { new byte[]{0,1,1,0}, new byte[]{0,5,1,0}, new byte[]{2,2,1,0},
            new byte[]{31,1,5,0}, new byte[]{1,3,1,0} })
        {
            if (socket.Send(request) != request.Length) throw new IOException(UI.T("查询未发完。", "Incomplete read request."));
            var timer = Stopwatch.StartNew();
            while (true)
            {
                byte[] h = ReadExactly(socket, 4, timer, request[0] == 1);
                if (h == null) break;
                byte[] data = ReadExactly(socket, h[3], timer);
                if (h[0] != request[0] || (h[0] != 31 && h[1] != request[1])) continue;
                int op = h[2] & 15;
                if (h[0] == 1 && (op == 3 || op == 4 || op == 6))
                {
                    if (op == 3)
                    {
                        result.VoiceStatus = data;
                        result.Voice = VoicePrompts.Parse(data);
                    }
                    break;
                }
                if (h[0] == 2 && (op == 3 || op == 4))
                {
                    if (op == 3 && data.Length == 4 && data[0] <= 100) result.Battery = data[0];
                    break;
                }
                if (op == 4) throw new InvalidDataException(UI.T("耳机拒绝查询 ", "Read rejected for ") + h[0] + "." + h[1] + "  " + BitConverter.ToString(data));
                if (h[0] == 0 && op == 3)
                {
                    if (h[1] == 5) result.Firmware = Encoding.ASCII.GetString(data).TrimEnd('\0');
                    break;
                }
                if (h[0] == 31 && op == 3) result.Parse(h[1], data);
                if (h[0] == 31 && h[1] == 1 && op == 6) break;
            }
        }
        result.Check();
        return result;
    }

    internal static Snapshot Read()
    {
        ulong mac = FindDevice();
        var errors = new List<string>();
        foreach (int channel in new[] { 8, 9 })
        {
            try
            {
                using (var socket = new Socket((AddressFamily)32, SocketType.Stream, (ProtocolType)3))
                {
                    Connect(socket, new RfcommEndpoint(mac, channel));
                    return ReadModes(socket, mac, channel);
                }
            }
            catch (SocketException e) { errors.Add(channel + " · " + e.SocketErrorCode); }
            catch (IOException e) { errors.Add(channel + " · " + e.Message); }
        }
        throw new IOException(UI.T("请检查耳机连接并退出手机端 Bose App。\r\n", "Check Bluetooth and close the Bose app on your phone.\r\n") + string.Join("    ", errors));
    }

    static void WriteSetting(Socket socket, byte block, byte function, byte[] payload)
    {
        byte[] request = new byte[4 + payload.Length];
        request[0] = block;
        request[1] = function;
        request[2] = 2; // SET_GET
        request[3] = (byte)payload.Length;
        Array.Copy(payload, 0, request, 4, payload.Length);
        if (socket.Send(request) != request.Length) throw new IOException(UI.T("保存请求未发完。", "Incomplete save request."));
        var timer = Stopwatch.StartNew();
        while (true)
        {
            byte[] h = ReadExactly(socket, 4, timer);
            byte[] data = ReadExactly(socket, h[3], timer);
            if (h[0] != block || h[1] != function) continue;
            int op = h[2] & 15;
            if (op == 4) throw new InvalidDataException(UI.T("耳机拒绝保存，错误码 ", "Settings rejected. Error ") + BitConverter.ToString(data));
            if (op == 6) return;
            if (op != 3) continue;
            if (block == 31 && function == 6 && data.Length == 47) data = Snapshot.ModePayload(data);
            if (block == 1 && function == 3)
            {
                var voice = VoicePrompts.Parse(data);
                if (voice != null) data = voice.Payload();
            }
            if (!data.SequenceEqual(payload))
                throw new InvalidDataException(UI.T("耳机返回的设置与保存内容不一致。", "Headset response differs from the requested settings."));
            return;
        }
    }

    internal static Snapshot Save(Snapshot original, Snapshot draft)
    {
        if (FindDevice() != original.Address) throw new IOException(UI.T("设备已变化，请重新读取。", "Device changed. Read again."));
        string error = draft.SelectionError();
        if (error != null) throw new InvalidDataException(error);
        using (var socket = new Socket((AddressFamily)32, SocketType.Stream, (ProtocolType)3))
        {
            Connect(socket, new RfcommEndpoint(original.Address, original.Channel));
            ApplyChanges(socket, original, draft);
        }
        return VerifySaved(Read(), original, draft);
    }

    internal static Snapshot VerifySaved(Snapshot actual, Snapshot original, Snapshot draft)
    {
        if (actual.Mask != draft.Mask || !actual.SameModes(draft))
            throw new InvalidDataException(UI.T("回读结果与预期不一致，请重新读取耳机。", "Verification failed. Read the headset again."));
        if (draft.VoiceChanged(original) && !draft.Voice.Matches(actual.Voice))
            throw new InvalidDataException(UI.T("语音提示回读不一致，请重新读取耳机。", "Voice prompt verification failed. Read the headset again."));
        return actual;
    }

    internal static void ApplyChanges(Socket socket, Snapshot original, Snapshot draft)
    {
        var live = ReadModes(socket, original.Address, original.Channel);
        if (live.Mask != original.Mask || !live.SameModes(original))
            throw new InvalidDataException(UI.T("耳机配置已变化，本次未写入。请重新读取。", "Settings changed on the headset. Nothing written. Read again."));

        var voice = draft.Voice;
        bool changeVoice = draft.VoiceChanged(original);
        if (changeVoice) voice.CheckWrite(original.Voice, live.Voice);

        bool edited = false;
        for (int i = 2; i < 4; i++)
        {
            var slot = draft.Slots[i];
            byte[] payload = Snapshot.ModePayload(slot);
            if (payload.SequenceEqual(Snapshot.ModePayload(live.Slots[i]))) continue;
            if (live.Slots[i][3] != 1 || slot[0] != i || !Snapshot.Available(slot))
                throw new InvalidDataException(UI.T("该位置不支持写入自定义模式。", "This slot cannot store a custom mode."));
            WriteSetting(socket, 31, 6, payload);
            edited = true;
        }
        // Mode creation may change the device's favorites. Read back before setting the list.
        if (edited)
        {
            live = ReadModes(socket, original.Address, original.Channel);
            if (!live.SameModes(draft))
                throw new InvalidDataException(UI.T("自定义模式回读不一致，已停止保存。", "Custom mode verification failed. Save stopped."));
            if (changeVoice) voice.CheckWrite(original.Voice, live.Voice);
        }
        if (draft.Mask != live.Mask)
            WriteSetting(socket, 31, 8, new byte[] { 4, (byte)draft.Mask });
        if (changeVoice)
            WriteSetting(socket, 1, 3, voice.Payload());
    }

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ModeWindow());
            return 0;
        }
        if (args.Length != 1 || args[0] != "--read") return 2;
        try
        {
            var data = Read();
            Console.WriteLine("Firmware {0} / RFCOMM {1} / Flags {2:X2}", data.Firmware, data.Channel, data.Flags);
            Console.WriteLine("Current: {0} / Battery: {1} / Cycle mask: {2:X2}", Snapshot.Name(data.Slots[data.Current]),
                data.Battery < 0 ? "?" : data.Battery + "%", data.Mask);
            var voice = data.Voice;
            if (data.VoiceStatus != null) Console.WriteLine("Voice status: " + BitConverter.ToString(data.VoiceStatus));
            if (voice == null) Console.WriteLine("Voice prompts unavailable");
            else Console.WriteLine("Voice prompts: {0} / Toggle: {1} / Language ID: {2} / Supported: {3:X8} / Battery prompt: {4}",
                voice.Enabled, voice.CanToggle, voice.Language, voice.Supported,
                voice.CanAnnounceBattery ? voice.AnnounceBattery.ToString() : "unavailable");
            foreach (var s in data.Slots)
                Console.WriteLine("{0}  {1}  Cycle={2}  ANC={3}  Wind={4}", s[0], Snapshot.Name(s), s[5] == 1,
                    s[46] == 1 ? "auto" : (10 - s[42]).ToString(), s[46] == 1);
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex.Message); }
        return 1;
    }

}
