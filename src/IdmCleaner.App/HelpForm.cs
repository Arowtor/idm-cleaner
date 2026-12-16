namespace IdmCleaner.App;

/// <summary>Built-in user guide, opened with the Help button or F1. Text comes from Lang.</summary>
internal sealed class HelpForm : Form
{
    public HelpForm()
    {
        Text = Lang.T("help_title");
        Width = 760;
        Height = 620;
        MinimumSize = new Size(620, 440);
        Font = new Font("Tahoma", 9.5f);
        StartPosition = FormStartPosition.CenterParent;

        var text = new RichTextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            RightToLeft = Lang.IsFa ? RightToLeft.Yes : RightToLeft.No,
            Font = new Font("Tahoma", 10f),
            Text = Lang.T("help_text"),
        };

        var close = new Button { Text = Lang.T("close"), Dock = DockStyle.Bottom, Height = 38 };
        close.Click += (_, _) => Close();

        Controls.Add(text);
        Controls.Add(close);
        text.BringToFront();
    }
}
