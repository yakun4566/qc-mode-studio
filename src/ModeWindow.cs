using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class ModeWindow : Form
{
    readonly ModeCheck[] choices = new ModeCheck[4];
    readonly ComboBox[] names = new ComboBox[4];
    readonly TrackBar[] strength = new TrackBar[4];
    readonly ModeCheck[] wind = new ModeCheck[4];
    readonly ModeCheck prompts = new ModeCheck(true);
    readonly ModePicker spokenLanguage = new ModePicker();
    readonly ModeCheck batteryPrompt = new ModeCheck(true);
    readonly ActionButton language = new ActionButton();
    readonly ActionButton reload = new ActionButton();
    readonly ActionButton save = new ActionButton { Primary = true };
    readonly float scale;
    Snapshot snapshot;
    Snapshot draft;
    bool busy, saving, dirty, verified;
    string failure;
    DateTime lastRead;

    static string T(string zh, string en) { return UI.T(zh, en); }

    int Px(int n) { return (int)Math.Round(n * scale); }

    void Place(Control control, int x, int y, int width, int height)
    {
        control.SetBounds(Px(x), Px(y), Px(width), Px(height));
        Controls.Add(control);
    }

    internal ModeWindow()
    {
        Text = "QC Mode Studio";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Color.FromArgb(243, 247, 249);
        ForeColor = Artwork.Ink;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        using (var g = CreateGraphics()) scale = g.DpiX / 96f;
        var screen = Screen.FromControl(this).WorkingArea;
        ClientSize = new Size(Math.Min(Px(852), screen.Width - 24), Math.Min(Px(736), screen.Height - 50));
        AutoScroll = true;
        AutoScrollMinSize = new Size(Px(852), Px(736));

        Place(language, 716, 16, 110, 34);
        language.Click += (sender, e) => {
            UI.English = !UI.English;
            Localize();
            if (snapshot != null)
            {
                for (int i = 2; i < 4; i++)
                    if (!Snapshot.Available(snapshot.Slots[i]))
                        names[i].Items[0] = NewMode;
                Preview();
            }
        };
        for (int i = 0; i < 4; i++)
        {
            int y = 328 + i * 55;
            var box = choices[i] = new ModeCheck(false);
            Place(box, 52, y + 10, 48, 34);
            box.CheckedChanged += (sender, e) => Preview();
            if (i < 2) continue;
            var combo = names[i] = new ModePicker { ItemHeight = Px(24) };
            Place(combo, 128, y + 14, 190, 28);
            combo.SelectedIndexChanged += (sender, e) => Preview();
            var slider = strength[i] = new TrackBar { Minimum = 0, Maximum = 10, LargeChange = 1, AutoSize = false,
                TickStyle = TickStyle.BottomRight, BackColor = Color.White, Enabled = false };
            Place(slider, 376, y + 10, 185, 38);
            slider.ValueChanged += (sender, e) => Preview();
            var filter = wind[i] = new ModeCheck(true);
            Place(filter, 690, y + 10, 48, 34);
            filter.CheckedChanged += (sender, e) => Preview();
        }
        Place(prompts, 181, 605, 48, 34);
        spokenLanguage.ItemHeight = Px(24);
        Place(spokenLanguage, 355, 608, 203, 28);
        Place(batteryPrompt, 752, 605, 48, 34);
        prompts.CheckedChanged += (sender, e) => Preview();
        spokenLanguage.SelectedIndexChanged += (sender, e) => Preview();
        batteryPrompt.CheckedChanged += (sender, e) => Preview();
        Place(reload, 546, 670, 116, 42);
        Place(save, 674, 670, 152, 42);
        save.Enabled = false;
        reload.Click += (sender, e) => Run(false);
        save.Click += (sender, e) => Run(true);
        Shown += (sender, e) => Run(false);
        Localize();
    }

    string NewMode { get { return T("＋ 新建自定义模式", "+ New custom mode"); } }

    void Localize()
    {
        language.Text = T("English", "简体中文");
        reload.Text = T("重新读取", "Reload");
        save.Text = T("保存到耳机", "Save to headset");
        prompts.AccessibleName = T("耳机语音提示", "Voice prompts");
        spokenLanguage.AccessibleName = T("播报语言", "Language");
        batteryPrompt.AccessibleName = T("开机电量播报", "Battery at startup");
        for (int i = 0; i < 4; i++)
        {
            string id = T("模式 ", "Mode ") + (i + 1);
            choices[i].AccessibleName = id + T(" 参与循环", " in button cycle");
            if (i < 2) continue;
            names[i].AccessibleName = id + T(" 名称", " name");
            strength[i].AccessibleName = id + T(" 降噪强度", " noise cancellation");
            wind[i].AccessibleName = id + T(" 风噪滤除", " wind block");
        }
        Invalidate(true);
    }

    void TextAt(Graphics g, string text, float size, Color color, int x, int y, int w, int h, bool bold = false)
    {
        using (var font = new Font(Font.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
        using (var brush = new SolidBrush(color))
        using (var format = new StringFormat { LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            g.DrawString(text, font, brush, new RectangleF(x, y, w, h), format);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
        g.ScaleTransform(scale, scale);
        Color ink = Artwork.Ink, muted = Artwork.Muted, teal = Artwork.Teal, mint = Artwork.Mint;
        Artwork.Logo(g, 26, 15, 36);
        TextAt(g, "QC Mode Studio", 19, ink, 71, 11, 185, 43, true);
        TextAt(g, "v" + Application.ProductVersion, 12, muted, 253, 13, 90, 40);
        Artwork.Banner(g);
        bool loaded = snapshot != null;
        var tint = Color.FromArgb(194, 214, 225);
        Artwork.Round(g, loaded ? mint : tint, 53, 92, 8, 8, 4);
        string state = busy ? (saving ? T("保存中", "Saving") : T("正在连接", "Connecting")) :
            loaded ? T("已读取", "Last read") + "  " + lastRead.ToString("HH:mm:ss") : T("未连接", "Disconnected");
        TextAt(g, state, 13, mint, 67, 81, 230, 30, true);
        TextAt(g, "QuietComfort Headphones", 27, Color.White, 49, 110, 473, 43, true);
        if (loaded)
        {
            Artwork.Round(g, tint, 53, 172, 25, 13, 3);
            Artwork.Round(g, ink, 54.5f, 173.5f, 22, 10, 2);
            Artwork.Round(g, tint, 79, 176, 2, 5, 1);
            if (snapshot.Battery > 0)
                Artwork.Round(g, mint, 56, 175, Math.Max(2, 19 * snapshot.Battery / 100f), 7, 1);
            TextAt(g, snapshot.Battery < 0 ? "—" : snapshot.Battery + "%", 14, Color.White, 87, 162, 55, 32, true);
            TextAt(g, T("当前  ", "Active  ") + Snapshot.Name(snapshot.Slots[snapshot.Current]), 14, tint, 151, 162, 175, 32);
            TextAt(g, T("固件  ", "Firmware  ") + snapshot.Firmware.Split('-')[0], 14, tint, 332, 162, 186, 32);
        }
        else TextAt(g, T("请打开耳机并通过 Windows 蓝牙连接。", "Power on your headset and connect it via Windows Bluetooth."), 14, tint, 51, 160, 500, 34);

        Artwork.Round(g, Artwork.Edge, 25, 231, 802, 326, 15);
        Artwork.Round(g, Color.White, 26, 232, 800, 324, 14);
        TextAt(g, T("左耳按键循环", "Button cycle"), 16, ink, 47, 240, 148, 42, true);
        if (draft != null)
        {
            int x = 199;
            using (var font = new Font(Font.FontFamily, 14, FontStyle.Bold, GraphicsUnit.Pixel))
            foreach (var s in draft.Slots.Where(row => (draft.Mask & (1 << row[0])) != 0))
            {
                if (x != 199) { TextAt(g, "›", 21, muted, x + 5, 243, 22, 32); x += 25; }
                string title = Snapshot.Name(s);
                int w = Math.Min(128, (int)Math.Ceiling(g.MeasureString(title, font).Width) + 20);
                Artwork.Round(g, Color.FromArgb(225, 245, 240), x, 246, w, 30, 9);
                TextAt(g, title, 14, teal, x + 9, 245, w - 13, 31, true);
                x += w;
            }
        }
        using (var brush = new SolidBrush(Color.FromArgb(245, 248, 250))) g.FillRectangle(brush, 27, 288, 798, 40);
        TextAt(g, T("参与循环", "Include"), 13, muted, 48, 289, 78, 37);
        TextAt(g, T("模式名称", "Mode"), 13, muted, 127, 289, 176, 37);
        TextAt(g, T("降噪强度", "Noise cancellation") + "   0 – 10", 13, muted, 382, 289, 248, 37);
        TextAt(g, T("风噪滤除", "Wind Block"), 13, muted, 691, 289, 122, 37);
        for (int i = 0; i < 4; i++)
        {
            int y = 328 + i * 55;
            if (i > 0) using (var p = new Pen(Artwork.Edge)) g.DrawLine(p, 48, y, 803, y);
            if (i < 2)
            {
                TextAt(g, i == 0 ? "Quiet" : "Aware", 15, ink, 127, y, 90, 54, true);
                TextAt(g, T(i == 0 ? "安静" : "感知外界", "Preset"), 13, muted, 215, y, 105, 54);
                if (loaded)
                {
                    Artwork.Round(g, i == 0 ? Color.FromArgb(124, 168, 169) : Artwork.Edge, 385, y + 25, 165, 5, 2);
                    TextAt(g, (10 - snapshot.Slots[i][42]) + " / 10", 14, muted, 573, y, 93, 54);
                    TextAt(g, T("关闭", "Off"), 14, muted, 692, y, 100, 54);
                }
            }
            else if (draft != null && Snapshot.Available(draft.Slots[i]))
            {
                TextAt(g, wind[i].Checked ? T("自动", "Auto") : strength[i].Value + " / 10", 14, teal, 573, y, 92, 54, true);
                TextAt(g, wind[i].Checked ? T("开", "On") : T("关", "Off"), 13, muted, 744, y, 52, 54);
            }
        }
        TextAt(g, T("风噪滤除开启时，耳机会自动调节降噪。取消勾选只会将模式移出循环。",
            "Wind Block manages noise cancellation automatically. Unchecking a mode keeps its settings."),
            13, muted, 29, 559, 798, 31);
        Artwork.Round(g, Artwork.Edge, 25, 591, 802, 62, 15);
        Artwork.Round(g, Color.White, 26, 592, 800, 60, 14);
        TextAt(g, prompts.AccessibleName, 16, ink, 47, 591, 134, 62, true);
        TextAt(g, spokenLanguage.AccessibleName, 14, muted, 266, 591, 87, 62);
        bool unavailable = loaded && (snapshot.Voice == null || !snapshot.Voice.CanAnnounceBattery);
        TextAt(g, unavailable ? T("电量播报不可用", "Battery prompt N/A") : batteryPrompt.AccessibleName,
            14, muted, 593, 591, 158, 62);
        DrawStatus(g);
    }

    string validation;

    void DrawStatus(Graphics g)
    {
        string message = verified ? T("已保存，重新连接后核对一致。", "Saved and verified after reconnecting.") :
            dirty ? T("有未保存的更改", "Unsaved changes") :
            T("使用下拉框创建或更改自定义模式。", "Choose a name to create or edit a custom mode.");
        if (draft != null && draft.Slots.Count(s => (draft.Mask & (1 << s[0])) != 0) == 1 && !verified)
            message = T("仅选一档时，按键无法切换到其他模式。", "One mode selected. The button cannot cycle.");
        if (validation != null) message = validation;
        if (failure != null) message = failure;
        if (busy) message = saving ? T("正在写入并重新连接核对…", "Saving and verifying settings…") : T("正在读取耳机…", "Reading headset…");
        Color color = !busy && (failure != null || validation != null) ? Color.Firebrick :
            (dirty || verified) ? Artwork.Teal : Artwork.Muted;
        using (var brush = new SolidBrush(color))
        using (var font = new Font(Font.FontFamily, 13, FontStyle.Regular, GraphicsUnit.Pixel))
        using (var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            g.DrawString(message, font, brush, new RectangleF(29,662,506,58), fmt);
    }

    int Selection()
    {
        int mask = 0;
        for (int i = 0; i < choices.Length; i++)
            if (choices[i].Checked) mask |= 1 << i;
        return mask;
    }

    Snapshot Pending()
    {
        var draft = snapshot.Draft(Selection());
        if (draft.Voice != null)
        {
            draft.Voice.Enabled = prompts.Checked;
            draft.Voice.AnnounceBattery = batteryPrompt.Checked;
            int id = Array.IndexOf(VoicePrompts.Languages, (string)spokenLanguage.SelectedItem);
            if (id >= 0) draft.Voice.Language = id;
        }
        for (int i = 2; i < 4; i++)
        {
            if (!names[i].Enabled) continue;
            var s = snapshot.Slots[i];
            int prompt = names[i].SelectedIndex > 0 ? Array.IndexOf(Snapshot.Prompts, (string)names[i].SelectedItem) : 0;
            if (prompt == 0 && !Snapshot.Available(s)) continue;
            if (prompt == 0 && strength[i].Value == 10 - s[42] && wind[i].Checked == (s[46] == 1)) continue;
            draft.Edit(i, prompt, strength[i].Value, wind[i].Checked);
        }
        return draft;
    }

    void Preview()
    {
        if (busy || snapshot == null) return;
        for (int i = 2; i < 4; i++)
        {
            bool present = Snapshot.Available(snapshot.Slots[i]) || names[i].SelectedIndex > 0;
            choices[i].Enabled = present;
            if (!present) choices[i].Checked = false;
            wind[i].Enabled = present && names[i].Enabled;
            strength[i].Enabled = wind[i].Enabled && !wind[i].Checked;
        }
        draft = Pending();
        dirty = draft.Mask != snapshot.Mask || !draft.SameModes(snapshot) || draft.VoiceChanged(snapshot);
        if (dirty) verified = false;
        validation = draft.SelectionError();
        if (dirty && Snapshot.Available(draft.Slots[2]) && Snapshot.Available(draft.Slots[3])
            && string.Equals(Snapshot.Name(draft.Slots[2]), Snapshot.Name(draft.Slots[3]), StringComparison.OrdinalIgnoreCase)
            && (names[2].SelectedIndex > 0 || names[3].SelectedIndex > 0))
            validation = T("请为两个自定义模式选择不同名称。", "Choose different names for the two custom modes.");
        save.Enabled = dirty && validation == null;
        Invalidate();
    }

    internal void Display(Snapshot data)
    {
        busy = true;
        snapshot = data;
        lastRead = DateTime.Now;
        var voice = data.Voice;
        prompts.Enabled = voice != null && voice.CanToggle;
        prompts.Checked = voice != null && voice.Enabled;
        batteryPrompt.Enabled = voice != null && voice.CanAnnounceBattery;
        batteryPrompt.Checked = voice != null && voice.AnnounceBattery;
        spokenLanguage.Items.Clear();
        if (voice == null) spokenLanguage.Items.Add("—");
        else
        {
            int current = voice.Language;
            spokenLanguage.Items.Add(current < VoicePrompts.Languages.Length ? VoicePrompts.Languages[current] : "#" + current);
            for (int id = 0; id < VoicePrompts.Languages.Length; id++)
                if (id != current && voice.Supports(id)) spokenLanguage.Items.Add(VoicePrompts.Languages[id]);
        }
        spokenLanguage.SelectedIndex = 0;
        spokenLanguage.Enabled = spokenLanguage.Items.Count > 1;
        foreach (var s in data.Slots)
        {
            int i = s[0];
            choices[i].Enabled = Snapshot.Available(s);
            choices[i].Checked = s[5] == 1;
            if (i < 2) continue;
            var name = names[i];
            name.Items.Clear();
            name.Items.Add(Snapshot.Available(s) ? Snapshot.Name(s) : NewMode);
            for (int id = 7; id <= 33; id++)
                if (Snapshot.Prompts[id] != Snapshot.Name(s)) name.Items.Add(Snapshot.Prompts[id]);
            name.SelectedIndex = 0;
            name.Enabled = s[3] == 1;
            strength[i].Value = 10 - s[42];
            wind[i].Checked = s[46] == 1;
        }
        busy = false;
        Preview();
    }

    bool CanDiscard()
    {
        return !dirty || MessageBox.Show(this,
            T("放弃尚未保存的更改？", "Discard your unsaved changes?"), Text,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && (saving || !CanDiscard())) e.Cancel = true;
        base.OnFormClosing(e);
    }

    async void Run(bool writing)
    {
        if (busy || (writing ? !save.Enabled : !CanDiscard())) return;
        var original = snapshot;
        var target = draft;
        busy = true;
        saving = writing;
        verified = dirty = false;
        failure = validation = null;
        language.Enabled = reload.Enabled = save.Enabled = false;
        prompts.Enabled = spokenLanguage.Enabled = batteryPrompt.Enabled = false;
        foreach (var box in choices) box.Enabled = false;
        for (int i = 2; i < 4; i++) names[i].Enabled = wind[i].Enabled = strength[i].Enabled = false;
        Invalidate();
        try
        {
            var data = await Task.Run(() => writing ? BoseQc.Save(original, target) : BoseQc.Read());
            if (IsDisposed) return;
            Display(data);
            verified = writing;
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            snapshot = draft = null;
            prompts.Checked = batteryPrompt.Checked = false;
            spokenLanguage.Items.Clear();
            foreach (var box in choices) box.Checked = false;
            for (int i = 2; i < 4; i++) { names[i].Items.Clear(); wind[i].Checked = false; }
            failure = ex.Message;
            if (writing) failure += T(" 部分设置可能已生效，请重新读取。", " Some changes may have applied. Reload to check.");
        }
        finally
        {
            busy = saving = false;
            if (!IsDisposed) { language.Enabled = reload.Enabled = true; Invalidate(true); }
        }
    }
}
