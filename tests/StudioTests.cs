using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

static class StudioTests
{
    static int checks;
    static void Assert(bool condition, string title)
    {
        if (!condition) throw new Exception(title);
        Console.WriteLine("PASS " + title);
        checks++;
    }

    static void Reject(Action test, string title)
    {
        try { test(); }
        catch (InvalidDataException) { Assert(true, title); return; }
        throw new Exception("Expected rejection: " + title);
    }

    // Invented sample values only. No registry access or Bluetooth connection.
    static Snapshot Sample()
    {
        var data = new Snapshot { Firmware = "1.0.6", Battery = 82, Current = 2, Flags = 9, Mask = 7 };
        data.Voice = VoicePrompts.Parse(new byte[]{0xE1,0,0,1,2,1,1});
        for (byte i = 0; i < 4; i++)
        {
            byte[] s = new byte[47];
            s[0] = i;
            s[2] = new byte[]{1,2,7,0}[i];
            if (i >= 2) { s[3] = s[4] = 1; s[41] = 9; }
            s[5] = (byte)((data.Mask >> i) & 1);
            s[42] = (byte)(i == 1 ? 10 : 0);
            s[46] = (byte)(i == 2 ? 1 : 0);
            data.Parse(6, s);
        }
        data.Check();
        return data;
    }

    static void Send(BinaryWriter output, byte block, byte function, byte op, params byte[] payload)
    {
        output.Write(new byte[]{ block, function, op, (byte)payload.Length });
        output.Write(payload);
    }

    static void SendVoice(BinaryWriter writer, VoicePrompts voice)
    {
        if (voice == null) { Send(writer,1,3,4,5); return; }
        byte flags = (byte)(0x80 | (voice.Enabled ? 0x20 : 0) | voice.Language);
        if (!voice.CanAnnounceBattery) Send(writer,1,3,3,flags,0,0,1,2);
        else Send(writer,1,3,3,flags,0,0,1,2,1,(byte)(voice.AnnounceBattery ? 1 : 0));
    }

    static int Serve(TcpListener listener, Snapshot live, string scenario)
    {
        int writes = 0;
        using (var peer = listener.AcceptTcpClient())
        using (var stream = peer.GetStream())
        using (var reader = new BinaryReader(stream))
        using (var writer = new BinaryWriter(stream))
        {
            peer.NoDelay = true;
            stream.ReadTimeout = 6000;
            while (true)
            {
                byte[] h = reader.ReadBytes(4);
                if (h.Length == 0) return writes;
                var data = reader.ReadBytes(h[3]);
                if (h[0] == 0 && h[2] == 1)
                    Send(writer,0,h[1],3,49,46,48,46,54);
                else if (h.SequenceEqual(new byte[]{2,2,1,0}))
                    Send(writer,2,2,3,82,255,255,0);
                else if (h.SequenceEqual(new byte[]{1,3,1,0}))
                    SendVoice(writer, live.Voice);
                else if (h.SequenceEqual(new byte[]{1,3,2,2}) || h.SequenceEqual(new byte[]{1,3,2,1}))
                {
                    writes++;
                    if (scenario == "voice rejected") { Send(writer,1,3,4,8); continue; }
                    var expected = scenario == "voice short" ? new byte[]{0x28} :
                        scenario == "voice switches" ? new byte[]{1,0} : new byte[]{0x28,1};
                    if (!data.SequenceEqual(expected)) throw new Exception("Unexpected voice payload");
                    live.Voice.Language = data[0] & 31;
                    live.Voice.Enabled = (data[0] & 32) != 0;
                    if (data.Length == 2) live.Voice.AnnounceBattery = data[1] == 1;
                    if (scenario == "voice wrong ack") live.Voice.Language = 1;
                    SendVoice(writer,live.Voice);
                    if (scenario == "voice wrong readback") live.Voice.Language = 1;
                }
                else if (h.SequenceEqual(new byte[]{31,1,5,0}))
                {
                    Send(writer,31,2,3,2,2,0,0,0,9);
                    Send(writer,31,3,3,(byte)live.Current);
                    foreach (var s in live.Slots)
                    {
                        s[5] = (byte)((live.Mask >> s[0]) & 1);
                        Send(writer,31,6,3,s);
                    }
                    Send(writer,31,8,3,4,(byte)live.Mask);
                    Send(writer,31,1,6);
                }
                else if (h.SequenceEqual(new byte[]{31,6,2,39}) && data[0] >= 2 && data[0] < 4)
                {
                    writes++;
                    if (scenario == "mode rejected") { Send(writer,31,6,4,8); continue; }
                    var slot = live.Slots[data[0]];
                    Array.Copy(data, slot, 3);
                    Array.Copy(data, 3, slot, 6, 32);
                    Array.Copy(data, 35, slot, 42, 3);
                    slot[46] = data[38];
                    Send(writer,31,6,3,scenario == "short echo" ? data : slot);
                    if (scenario == "wrong mode readback") slot[42] = 3;
                    if (scenario == "implicit favorite") live.Mask = 15;
                }
                else if (h.SequenceEqual(new byte[]{31,8,2,2}) && data[0] == 4)
                {
                    writes++;
                    if (scenario == "favorites rejected") { Send(writer,31,8,4,5); continue; }
                    if (scenario != "wrong mask readback") live.Mask = data[1];
                    Send(writer,31,8,3,4,scenario == "wrong ack" ? (byte)0 : data[1]);
                }
                else throw new Exception("Unexpected operation");
            }
        }
    }

    static void Exchange(string scenario, int count, bool reject = false)
    {
        var original = Sample();
        var live = Sample();
        if (scenario == "unsupported voice") original.Voice = live.Voice = null;
        if (scenario == "voice short")
        {
            original.Voice.CanAnnounceBattery = live.Voice.CanAnnounceBattery = false;
            original.Voice.AnnounceBattery = live.Voice.AnnounceBattery = false;
        }
        bool voiceOnly = scenario.StartsWith("voice ");
        var draft = original.Draft(voiceOnly || scenario == "implicit favorite" ? 7 : 15);
        if (!voiceOnly) draft.Edit(3,11,5,false);
        if (scenario == "voice switches") draft.Voice.Enabled = draft.Voice.AnnounceBattery = false;
        else if (voiceOnly || scenario == "combined") draft.Voice.Language = 8;
        if (scenario == "voice stale") live.Voice.Enabled = false;
        if (scenario == "voice unavailable language") draft.Voice.Language = 15;
        if (scenario == "both custom slots") draft.Edit(2,0,7,false);
        if (scenario == "stale") live.Edit(2,8,10,true);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var worker = Task.Run(() => Serve(listener,live,scenario));
        try
        {
            using (var peer = new TcpClient())
            {
                peer.Connect((IPEndPoint)listener.LocalEndpoint);
                peer.NoDelay = true;
                Action operation = () => {
                    BoseQc.ApplyChanges(peer.Client, original, draft);
                    var actual = BoseQc.ReadModes(peer.Client, 0, 8);
                    BoseQc.VerifySaved(actual, original, draft);
                    if (actual.Battery != 82) throw new Exception("Battery did not parse");
                };
                if (reject) Reject(operation,scenario); else operation();
            }
            Assert(worker.GetAwaiter().GetResult() == count, scenario + " / writes");
        }
        finally { listener.Stop(); }
    }

    static void Render(bool en)
    {
        UI.English = en;
        var data = Sample();
        data.Edit(3,11,5,false);
        using (var window = new ModeWindow())
        {
            foreach (Control c in window.Controls) GC.KeepAlive(c.Handle);
            window.Display(data);
            using (var bmp = new Bitmap(window.ClientSize.Width,window.ClientSize.Height))
            using (var whole = new Bitmap(window.Width,window.Height))
            {
                window.DrawToBitmap(whole,new Rectangle(Point.Empty,window.Size));
                int border = (whole.Width - bmp.Width)/2;
                using (var g = Graphics.FromImage(bmp))
                {
                    g.DrawImageUnscaled(whole,-border,border + bmp.Height - whole.Height);
                    // The form is never shown. Render child handles separately for WM_PRINT.
                    foreach (Control c in window.Controls)
                    using (var layer = new Bitmap(c.Width,c.Height,PixelFormat.Format24bppRgb))
                    {
                        c.DrawToBitmap(layer,new Rectangle(Point.Empty,c.Size));
                        var picker = c as ModePicker;
                        // Hidden native combos skip the parent WM_DRAWITEM callback.
                        if (picker != null && picker.SelectedIndex >= 0)
                        using (var item = Graphics.FromImage(layer))
                            picker.DrawName(item, new Rectangle(2,2,c.Width-SystemInformation.VerticalScrollBarWidth-5,
                                c.Height-4),picker.SelectedIndex,false);
                        g.DrawImageUnscaled(layer,c.Left,c.Top);
                    }
                }
                bmp.Save(en ? "docs/studio_en.png" : "docs/studio_zh.png",ImageFormat.Png);
            }
        }
    }

    static void CheckEditor()
    {
        UI.English = true;
        using (var window = new ModeWindow())
        {
            foreach (Control c in window.Controls) GC.KeepAlive(c.Handle);
            window.Display(Sample());
            var names = window.Controls.OfType<ModePicker>().OrderBy(c => c.Top).ToArray();
            var boxes = window.Controls.OfType<ModeCheck>().Where(c => c.AccessibleName.StartsWith("Mode "))
                .OrderBy(c => c.Left).ThenBy(c => c.Top).ToArray();
            var sliders = window.Controls.OfType<TrackBar>().OrderBy(c => c.Top).ToArray();
            var save = window.Controls.OfType<ActionButton>().Single(c => c.Primary);
            Assert(!save.Enabled && boxes[2].Checked && !boxes[3].Enabled, "initial cycle and empty slot");
            Assert(boxes[4].Checked && !sliders[0].Enabled, "wind disables slider");
            var prompts = window.Controls.OfType<ModeCheck>().Single(c => c.AccessibleName == "Voice prompts");
            var battery = window.Controls.OfType<ModeCheck>().Single(c => c.AccessibleName == "Battery at startup");
            Assert(prompts.Checked && battery.Checked && names[2].Items.Count == 2, "voice capabilities");
            names[2].SelectedItem = "中文（普通话）";
            Assert(save.Enabled && UI.English, "Mandarin independent of UI language");
            names[2].SelectedIndex = 0;
            Assert(!save.Enabled, "restore voice language");
            names[1].SelectedItem = "Commute";
            Assert(!save.Enabled, "duplicate name");
            names[1].SelectedItem = "Work";
            sliders[1].Value = 5;
            Assert(save.Enabled && boxes[3].Enabled && !boxes[3].Checked, "new mode without cycle change");
            boxes[3].Checked = true;
            names[1].SelectedIndex = 0;
            Assert(!boxes[3].Checked && !save.Enabled, "cancel creation");
            boxes[4].Checked = false;
            Assert(sliders[0].Enabled && save.Enabled, "manual control after wind is disabled");
            for (int i = 0; i < 3; i++) boxes[i].Checked = false;
            Assert(!save.Enabled, "empty cycle blocked in editor");
            var unsupported = Sample();
            unsupported.Voice = null;
            window.Display(unsupported);
            Assert(!prompts.Enabled && !battery.Enabled && !names[2].Enabled && boxes[0].Enabled, "modes available without voice");
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        if (args.Contains("--screenshots")) { Render(false); Render(true); return; }
        var data = Sample();
        Assert(data.Voice.Enabled && data.Voice.CanToggle && data.Voice.Language == 1 && data.Voice.Supports(8)
            && !data.Voice.Supports(15) && data.Voice.AnnounceBattery, "voice status and supported language mask");
        var locked = VoicePrompts.Parse(new byte[]{0x41,0,0,0x81,2,0,1});
        Assert(!locked.CanToggle && !locked.CanAnnounceBattery && locked.Supports(15), "read-only switches");
        var changed = locked.Copy();
        changed.Enabled = true;
        Reject(() => changed.CheckWrite(locked,locked),"locked prompt switch");
        Assert(VoicePrompts.Parse(new byte[3]) == null, "unknown voice status");
        Assert(!Snapshot.Available(data.Slots[3]),"empty custom slot despite retained flag");
        Assert(data.Draft(0).SelectionError()!=null,"empty selection");
        Assert(data.Draft(15).SelectionError()!=null,"cannot include blank slot");
        Reject(() => data.Edit(0,7,4,false),"immutable presets");
        Reject(() => data.Edit(2,7,11,false),"invalid level");
        Reject(() => data.Parse(6,new byte[48]),"unsupported format");
        data.Slots[3][5] = 1;
        Reject(data.Check,"inconsistent mask");
        data = Sample();
        var copy = data.Draft(15);
        copy.Edit(3,11,5,false);
        var raw = Snapshot.ModePayload(copy.Slots[3]);
        Assert(raw.Length==39 && raw[0]==3 && raw[2]==11 && raw[35]==5 && raw[38]==0 &&
            Snapshot.Name(copy.Slots[3])=="Work" && !Snapshot.Available(data.Slots[3]),"Work and isolated draft");
        copy.Edit(3,0,0,false);
        Assert(copy.Slots[3][42]==10 && copy.Slots[3][2]==11,"inverted level and preserved name");
        copy.Edit(3,0,3,true);
        Assert(copy.Slots[3][42]==0 && copy.Slots[3][46]==1,"automatic wind control");
        Exchange("create and include",2);
        Exchange("both custom slots",3);
        Exchange("short echo",2);
        Exchange("stale",0,true);
        Exchange("wrong ack",2,true);
        Exchange("mode rejected",1,true);
        Exchange("wrong mode readback",1,true);
        Exchange("implicit favorite",2);
        Exchange("favorites rejected",2,true);
        Exchange("wrong mask readback",2,true);
        Exchange("voice Mandarin",1);
        Exchange("voice switches",1);
        Exchange("voice short",1);
        Exchange("voice stale",0,true);
        Exchange("voice unavailable language",0,true);
        Exchange("voice rejected",1,true);
        Exchange("voice wrong ack",1,true);
        Exchange("voice wrong readback",1,true);
        Exchange("unsupported voice",2);
        Exchange("combined",3);
        CheckEditor();
        Console.WriteLine("Passed " + checks + " checks");
    }
}
