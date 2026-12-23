using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class ModePicker : ComboBox
{
    public ModePicker()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        Enabled = false;
        FlatStyle = FlatStyle.Flat;
        BackColor = Color.FromArgb(243,247,249);
        ForeColor = Artwork.Ink;
        MaxDropDownItems = 9;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        DrawName(e.Graphics, e.Bounds, e.Index, selected);
        e.DrawFocusRectangle();
    }

    internal void DrawName(Graphics g, Rectangle bounds, int index, bool selected)
    {
        using (var brush = new SolidBrush(selected ? Artwork.Teal : BackColor))
            g.FillRectangle(brush, bounds);
        using (var ink = new SolidBrush(selected ? Color.White : Enabled ? ForeColor : Artwork.Muted))
        using (var fmt = new StringFormat { LineAlignment = StringAlignment.Center,
            Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            g.DrawString(Items[index].ToString(), Font, ink, Rectangle.Inflate(bounds,-5,0), fmt);
    }
}

// Keep keyboard focus, Space and the accessibility state of a native check box.
sealed class ModeCheck : CheckBox
{
    readonly bool toggle;
    public ModeCheck(bool toggle)
    {
        this.toggle = toggle;
        Enabled = false;
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.ScaleTransform(Width / 48f, Height / 34f);
        Color edge = Enabled ? Artwork.Teal : Color.FromArgb(190, 203, 212);
        if (toggle)
        {
            Artwork.Round(g, Checked ? edge : Color.FromArgb(190, 202, 211), 4, 6, 40, 22, 11);
            g.FillEllipse(Brushes.White, Checked ? 25 : 7, 9, 16, 16);
        }
        else
        {
            Artwork.Round(g, Checked ? edge : Color.FromArgb(155, 174, 187), 15, 8, 18, 18, 5);
            if (!Checked) Artwork.Round(g, Enabled ? Color.White : Artwork.Edge, 16.5f, 9.5f, 15, 15, 3.5f);
            else using (var p = new Pen(Color.White, 2.1f))
                g.DrawLines(p, new Point[] { new Point(19,17), new Point(23,21), new Point(29,14) });
        }
        g.ResetTransform();
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
    }

    protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
}

sealed class ActionButton : Button
{
    public bool Primary;
    bool hover;
    public ActionButton()
    {
        Cursor = Cursors.Hand;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        DoubleBuffered = true;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Parent.BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float r = Height / 4.8f;
        Color fill = !Enabled ? Artwork.Edge : Primary ? (hover ? Color.FromArgb(0,91,87) : Artwork.Teal) : Color.White;
        if (Primary) Artwork.Round(g, fill, 0, 0, Width - 1, Height - 1, r);
        else
        {
            Artwork.Round(g, hover && Enabled ? Artwork.Teal : Color.FromArgb(190, 204, 214), 0, 0, Width - 1, Height - 1, r);
            Artwork.Round(g, fill, 1, 1, Width - 3, Height - 3, r - 1);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, !Enabled ? Artwork.Muted : Primary ? Color.White : Artwork.Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-5,-5));
    }
}
