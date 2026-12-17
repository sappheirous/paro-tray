using System;
using System.Drawing;
using System.Windows.Forms;
using ParoTray.Device;

namespace ParoTray.UI;

internal sealed class DpiEditor : Form
{
    private readonly bool contrast = SystemInformation.HighContrast;
    private readonly float scale;
    private readonly Color accent = Color.FromArgb(118, 205, 255);
    private readonly TextBox x;
    private readonly TextBox y;
    private readonly Button apply;
    private readonly Label hint;
    internal int Value { get; private set; }

    private int Px(int units) => (int)Math.Round(units * scale);

    internal DpiEditor(MouseSettings settings)
    {
        DpiTable table = settings.Dpi;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
        {
            scale = g.DpiX / 96f;
        }

        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 14 * scale, GraphicsUnit.Pixel);
        Text = "Custom DPI";
        ShowIcon = ShowInTaskbar = MaximizeBox = MinimizeBox = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(Px(332), Px(204));
        BackColor = contrast ? SystemColors.Window : Color.FromArgb(34, 39, 44);
        ForeColor = contrast ? SystemColors.WindowText : Color.White;
        Caption("Profile " + settings.Profile + "   ·   Stage " + table.Stage, 20, 12, 292);
        x = Field(
            table.Split ? "X axis" : "Sensitivity",
            DpiTable.X(table.Current),
            20,
            table.Split ? 140 : 292
        );
        if (table.Split)
        {
            y = Field("Y axis", DpiTable.Y(table.Current), 172, 140);
        }

        hint = Caption("100–30,000 DPI in steps of 50", 20, 112, 292);
        apply = CommandButton("Apply", 20, DialogResult.OK);
        var cancel = CommandButton("Cancel", 172, DialogResult.Cancel);
        AcceptButton = apply;
        CancelButton = cancel;
        x.TextChanged += ValidateInput;
        if (y != null)
        {
            y.TextChanged += ValidateInput;
        }

        ValidateInput(null, EventArgs.Empty);
        ActiveControl = x;
        x.SelectAll();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!contrast)
        {
            int dark = 1;
            PopupSurface.DwmSetWindowAttribute(Handle, 20, ref dark, 4);
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Point p = Cursor.Position;
        Rectangle work = Screen.FromPoint(p).WorkingArea;
        Location = new Point(
            Math.Max(work.Left, Math.Min(p.X - Width / 2, work.Right - Width)),
            Math.Max(work.Top, Math.Min(p.Y - Height - Px(8), work.Bottom - Height))
        );
    }

    private Label Caption(string text, int left, int top, int width)
    {
        var label = new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft };
        label.SetBounds(Px(left), Px(top), Px(width), Px(24));
        Controls.Add(label);
        return label;
    }

    private TextBox Field(string name, int dpi, int left, int width)
    {
        Caption(name, left, 46, width);
        Color fill = contrast ? SystemColors.Window : Color.FromArgb(49, 56, 62);
        var panel = new Panel { BackColor = fill };
        panel.SetBounds(Px(left), Px(72), Px(width), Px(36));
        Controls.Add(panel);
        var line = new Panel { Dock = DockStyle.Bottom, Height = Px(2) };
        var box = new TextBox
        {
            AccessibleName = name + " DPI",
            Text = dpi.ToString(),
            BorderStyle = BorderStyle.None,
            BackColor = fill,
            ForeColor = ForeColor,
        };
        box.SetBounds(Px(10), Px(8), Px(width - 20), Px(20));
        panel.Controls.Add(box);
        panel.Controls.Add(line);
        line.BackColor = contrast ? ForeColor : Color.Gray;
        box.Enter += delegate
        {
            line.BackColor = contrast ? SystemColors.Highlight : accent;
        };
        box.Leave += delegate
        {
            line.BackColor = contrast ? ForeColor : Color.Gray;
        };
        panel.Click += delegate
        {
            box.Focus();
        };
        box.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Up && e.KeyCode != Keys.Down)
            {
                return;
            }

            e.SuppressKeyPress = true;
            if (!Read(box, out int current))
            {
                return;
            }

            int next = current + (e.KeyCode == Keys.Up ? DpiTable.Step : -DpiTable.Step);
            if (DpiTable.Valid(next))
            {
                box.Text = next.ToString();
            }

            box.SelectAll();
        };
        return box;
    }

    private Button CommandButton(string title, int left, DialogResult result)
    {
        var button = new Button
        {
            Text = title,
            DialogResult = result,
            FlatStyle = FlatStyle.Flat,
        };
        button.SetBounds(Px(left), Px(152), Px(140), Px(34));
        if (!contrast)
        {
            button.FlatAppearance.BorderSize = 0;
            button.BackColor = Color.FromArgb(55, 63, 70);
            button.ForeColor = Color.White;
        }

        Controls.Add(button);
        return button;
    }

    private static bool Read(TextBox box, out int value) =>
        int.TryParse(box.Text, out value) && DpiTable.Valid(value);

    private void ValidateInput(object sender, EventArgs e)
    {
        int b;
        bool valid = Read(x, out int a);
        b = a;
        if (y != null && !Read(y, out b))
        {
            valid = false;
        }

        Value = valid ? DpiTable.Pair(a, b) : 0;
        apply.Enabled = valid;
        hint.Text = valid ? "100–30,000 DPI in steps of 50" : "Enter 100–30,000 in steps of 50.";
        if (!contrast)
        {
            apply.BackColor = valid ? accent : Color.FromArgb(55, 63, 70);
            apply.ForeColor = Color.Black;
            hint.ForeColor = valid ? Color.LightGray : Color.LightSalmon;
        }
    }
}
