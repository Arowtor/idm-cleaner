using System.Security.Cryptography;
using IdmCleaner.Core;

namespace IdmCleaner.App;

/// <summary>
/// Full backup / restore (.idmbak single file), portable links+passwords file
/// (.idmlinks), local DPAPI vault for archive passwords, and sending links to
/// IDM (COM with CLI fallback, queue-only or immediate).
/// </summary>
internal sealed class BackupForm : Form
{
    private readonly RegistryStore _store = new();
    private readonly VaultStore _vault;

    private TextBox _bkPassText = null!;
    private CheckBox _bkPassEnable = null!;
    private CheckBox _bkIncludeTemp = null!;
    private CheckBox _bkIncludeData = null!;
    private Label _bkStatus = null!;

    private TextBox _restorePathText = null!;
    private TextBox _restorePassText = null!;
    private Label _inspectLabel = null!;
    private CheckBox _relaunchCheck = null!;
    private CheckBox _remapCheck = null!;
    private string? _selectedBackup;

    private TextBox _linksText = null!;
    private Label _linksCountLabel = null!;
    private TextBox _pwText = null!;
    private CheckBox _linksPassEnable = null!;
    private TextBox _linksPassText = null!;
    private List<CollectedLink> _parsedLinks = new();

    public BackupForm()
    {
        _vault = new VaultStore(Path.Combine(AppContext.BaseDirectory, "vault.dat"));
        Text = Lang.T("btn_backup_links");
        Width = 1020;
        Height = 700;
        MinimumSize = new Size(860, 560);
        Font = new Font("Tahoma", 9f);
        StartPosition = FormStartPosition.CenterParent;
        AllowDrop = true;
        DragEnter += OnDragEnter;
        DragDrop += OnDragDrop;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        var tabBackup = new TabPage(Lang.T("tab_backup"));
        var tabLinks = new TabPage(Lang.T("tab_links"));
        tabs.TabPages.Add(tabBackup);
        tabs.TabPages.Add(tabLinks);
        BuildBackupTab(tabBackup);
        BuildLinksTab(tabLinks);
        Controls.Add(tabs);

        try { _pwText.Text = string.Join(Environment.NewLine, _vault.Load()); }
        catch { /* vault is best-effort */ }
    }

    // ---------------- Backup & Restore tab ----------------

    private void BuildBackupTab(TabPage tab)
    {
        var grpBackup = new GroupBox { Text = Lang.T("bk_create_btn"), Dock = DockStyle.Top, Height = 168, Padding = new Padding(12) };
        _bkPassEnable = new CheckBox { Text = Lang.T("bk_pass_enable"), Location = new Point(14, 26), AutoSize = true };
        _bkPassText = new TextBox { Location = new Point(220, 24), Width = 260, Enabled = false, UseSystemPasswordChar = true };
        _bkPassEnable.CheckedChanged += (_, _) => _bkPassText.Enabled = _bkPassEnable.Checked;
        _bkIncludeData = new CheckBox { Text = Lang.T("bk_include_data"), Location = new Point(14, 56), AutoSize = true, Checked = true };
        _bkIncludeTemp = new CheckBox { Text = Lang.T("bk_include_temp"), Location = new Point(14, 84), AutoSize = true };
        var createBtn = new Button
        {
            Text = Lang.T("bk_create_btn"),
            Location = new Point(14, 116),
            Width = 240,
            Height = 36,
            BackColor = Color.FromArgb(46, 140, 60),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9.5f, FontStyle.Bold),
        };
        createBtn.Click += async (_, _) => await CreateBackupAsync();
        _bkStatus = new Label { Location = new Point(270, 122), Width = 700, AutoSize = false };
        grpBackup.Controls.AddRange(new Control[] { _bkPassEnable, _bkPassText, _bkIncludeData, _bkIncludeTemp, createBtn, _bkStatus });

        var grpRestore = new GroupBox { Text = Lang.T("bk_restore_btn"), Dock = DockStyle.Top, Height = 246, Padding = new Padding(12) };
        _restorePathText = new TextBox { Location = new Point(14, 28), Width = 680, ReadOnly = true };
        var browseBtn = new Button { Text = "...", Location = new Point(704, 26), Width = 44, Height = 28 };
        browseBtn.Click += (_, _) => SelectBackupFile();
        _inspectLabel = new Label { Location = new Point(14, 62), Width = 940, Height = 52, AutoSize = false };
        var passLbl = new Label { Text = Lang.T("bk_pass_enable"), Location = new Point(14, 122), AutoSize = true };
        _restorePassText = new TextBox { Location = new Point(220, 120), Width = 260, UseSystemPasswordChar = true };
        _relaunchCheck = new CheckBox { Text = Lang.T("temp_relaunch"), Location = new Point(500, 122), AutoSize = true, Checked = true };
        var restoreBtn = new Button
        {
            Text = Lang.T("bk_restore_btn"),
            Location = new Point(14, 152),
            Width = 260,
            Height = 38,
            BackColor = Color.FromArgb(192, 45, 45),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9.5f, FontStyle.Bold),
        };
        restoreBtn.Click += async (_, _) => await RestoreAsync();
        _remapCheck = new CheckBox { Text = Lang.T("bk_remap_current"), Location = new Point(14, 198), AutoSize = true, Checked = true };
        var remapTip = new ToolTip();
        remapTip.SetToolTip(_remapCheck, Lang.T("bk_remap_tip"));
        grpRestore.Controls.AddRange(new Control[] { _restorePathText, browseBtn, _inspectLabel, passLbl, _restorePassText, _relaunchCheck, restoreBtn, _remapCheck });

        tab.Controls.Add(grpRestore);
        tab.Controls.Add(grpBackup);
        grpRestore.BringToFront();
        grpBackup.BringToFront();
    }

    private string? BackupPassphrase() =>
        _bkPassEnable.Checked && !string.IsNullOrEmpty(_bkPassText.Text) ? _bkPassText.Text : null;

    private async Task CreateBackupAsync()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "IDM Cleaner backup (*.idmbak)|*.idmbak",
            FileName = $"IDM-Backup-{DateTime.Now:yyyyMMdd-HHmmss}.idmbak",
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        var archivePasswords = PwLines();
        var options = new FullBackupOptions
        {
            IncludeDataFiles = _bkIncludeData.Checked,
            IncludeTempParts = _bkIncludeTemp.Checked,
            Passphrase = BackupPassphrase(),
        };
        try
        {
            _bkStatus.Text = "...";
            var info = await Task.Run(() => FullBackupService.Create(dlg.FileName, options, archivePasswords));
            _bkStatus.Text = Lang.F("bk_done_backup", dlg.FileName, info.EntryCount, info.PasswordsEncrypted);
            MessageBox.Show(this, Lang.F("bk_done_backup", dlg.FileName, info.EntryCount, info.PasswordsEncrypted),
                Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            _bkStatus.Text = ex.Message;
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void SelectBackupFile()
    {
        using var dlg = new OpenFileDialog { Filter = "IDM Cleaner backup (*.idmbak)|*.idmbak" };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        _selectedBackup = dlg.FileName;
        _restorePathText.Text = dlg.FileName;
        try
        {
            var info = FullBackupService.Inspect(dlg.FileName);
            _inspectLabel.Text = Lang.F("bk_inspect_fmt", info.CreatedAt, info.EntryCount, info.PasswordsEncrypted, info.IncludesTempParts);
        }
        catch (Exception ex)
        {
            _inspectLabel.Text = ex.Message;
        }
    }

    private bool CloseIdmIfRunning()
    {
        if (!IdmProcess.IsRunning()) return true;
        if (IdmProcess.TryCloseGracefully(8)) return true;
        var kill = MessageBox.Show(this, Lang.T("closeidm_question"), Lang.T("closeidm_title"),
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (kill == DialogResult.Yes)
        {
            IdmProcess.Kill();
            return true;
        }
        MessageBox.Show(this, Lang.T("temp_aborted"));
        return false;
    }

    private async Task RestoreAsync()
    {
        if (string.IsNullOrEmpty(_selectedBackup) || !File.Exists(_selectedBackup))
        {
            MessageBox.Show(this, Lang.T("bk_need_file"));
            return;
        }

        string? passphrase = string.IsNullOrEmpty(_restorePassText.Text) ? null : _restorePassText.Text;
        string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
            DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-prerestore");
        string preBackupPath = Path.Combine(backupDir, $"pre-restore-{DateTime.Now:yyyyMMdd-HHmmss}.idmbak");
        try
        {
            await Task.Run(() => FullBackupService.Create(preBackupPath,
                new FullBackupOptions { Passphrase = null }, PwLines()));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("bk_prebackup_failed", ex.Message), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!CloseIdmIfRunning()) return;

        try
        {
            var result = await Task.Run(() => RestoreService.Restore(_selectedBackup,
                new RestoreOptions { Passphrase = passphrase, RemapPathsToCurrent = _remapCheck.Checked }));
            if (result.ArchivePasswords.Count > 0)
            {
                try { _vault.Save(result.ArchivePasswords); } catch { }
                _pwText.Text = string.Join(Environment.NewLine, result.ArchivePasswords);
            }
            if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());
            MessageBox.Show(this,
                Lang.F("bk_restore_done", result.ManifestEntries, result.DataFilesRestored, result.ArchivePasswords.Count, preBackupPath, result.PathsRemapped),
                Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (CryptographicException)
        {
            MessageBox.Show(this, Lang.T("bk_wrong_pass"), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());
        }
    }

    // ---------------- Links & Passwords tab ----------------

    private void BuildLinksTab(TabPage tab)
    {
        var hint = new Label { Text = Lang.T("links_hint"), Location = new Point(12, 8), Width = 960, Height = 34 };
        _linksText = new TextBox
        {
            Location = new Point(12, 44),
            Width = 960,
            Height = 190,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            WordWrap = false,
        };
        var rowY = 244;
        var parseBtn = new Button { Text = Lang.T("btn_parse"), Location = new Point(12, rowY), Width = 170, Height = 34 };
        parseBtn.Click += (_, _) => { RefreshParsed(); };
        _linksCountLabel = new Label { Location = new Point(192, rowY + 8), Width = 300 };
        var addQueueBtn = new Button
        {
            Text = Lang.T("btn_add_queue"), Location = new Point(500, rowY), Width = 170, Height = 34,
            BackColor = Color.FromArgb(35, 95, 180), ForeColor = Color.White, Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        addQueueBtn.Click += async (_, _) => await SendLinksAsync(addOnly: true);
        var dlNowBtn = new Button
        {
            Text = Lang.T("btn_download_now"), Location = new Point(680, rowY), Width = 150, Height = 34,
            BackColor = Color.FromArgb(46, 140, 60), ForeColor = Color.White, Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        dlNowBtn.Click += async (_, _) => await SendLinksAsync(addOnly: false);

        _linksPassEnable = new CheckBox { Text = Lang.T("links_pass_enable"), Location = new Point(12, 292), AutoSize = true };
        _linksPassText = new TextBox { Location = new Point(330, 290), Width = 220, Enabled = false, UseSystemPasswordChar = true };
        _linksPassEnable.CheckedChanged += (_, _) => _linksPassText.Enabled = _linksPassEnable.Checked;
        var saveLinksBtn = new Button { Text = Lang.T("btn_save_links"), Location = new Point(560, 288), Width = 210, Height = 32 };
        saveLinksBtn.Click += (_, _) => SaveLinksFile();
        var loadLinksBtn = new Button { Text = Lang.T("btn_load_links"), Location = new Point(780, 288), Width = 190, Height = 32 };
        loadLinksBtn.Click += (_, _) => LoadLinksFile();

        var pwLbl = new Label { Text = Lang.T("pw_label"), Location = new Point(12, 336), Width = 700 };
        _pwText = new TextBox
        {
            Location = new Point(12, 362),
            Width = 700,
            Height = 100,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
        };
        var savePwBtn = new Button { Text = Lang.T("btn_save_pw"), Location = new Point(722, 362), Width = 248, Height = 36 };
        savePwBtn.Click += (_, _) =>
        {
            _vault.Save(PwLines());
            MessageBox.Show(this, Lang.T("pw_saved"), Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        };

        tab.Controls.AddRange(new Control[]
        {
            hint, _linksText, parseBtn, _linksCountLabel, addQueueBtn, dlNowBtn,
            _linksPassEnable, _linksPassText, saveLinksBtn, loadLinksBtn, pwLbl, _pwText, savePwBtn,
        });
    }

    private List<string> PwLines() =>
        (_pwText?.Text ?? "")
        .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToList();

    private void RefreshParsed()
    {
        _parsedLinks = LinkParser.Extract(_linksText.Text);
        _linksCountLabel.Text = Lang.F("links_count_fmt", _parsedLinks.Count);
    }

    private string? LinksPassphrase() =>
        _linksPassEnable.Checked && !string.IsNullOrEmpty(_linksPassText.Text) ? _linksPassText.Text : null;

    private async Task SendLinksAsync(bool addOnly)
    {
        RefreshParsed();
        if (_parsedLinks.Count == 0)
        {
            MessageBox.Show(this, Lang.F("links_count_fmt", 0));
            return;
        }
        string? savePath = _store.GetDownloadFolder();
        var sender = new IdmLinkSender();
        int ok = 0, fail = 0;
        string? firstError = null;
        var links = _parsedLinks.ToList();
        await Task.Run(() =>
        {
            foreach (var link in links)
            {
                string? fileName = null;
                if (Uri.TryCreate(link.Url, UriKind.Absolute, out var uri))
                {
                    string last = Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath));
                    if (!string.IsNullOrWhiteSpace(last)) fileName = last;
                }
                var r = sender.Send(link, savePath, fileName, addOnly);
                if (r.Success) ok++; else { fail++; firstError ??= r.Error; }
            }
        });
        MessageBox.Show(this,
            Lang.F("links_sent_done", ok, fail) + (firstError != null ? $"\n{firstError}" : ""),
            Lang.T("done"), MessageBoxButtons.OK, fail > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
    }

    private void SaveLinksFile()
    {
        RefreshParsed();
        using var dlg = new SaveFileDialog
        {
            Filter = "Links & passwords (*.idmlinks)|*.idmlinks",
            FileName = $"links-passwords-{DateTime.Now:yyyyMMdd-HHmmss}.idmlinks",
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        try
        {
            LinksFileService.Create(dlg.FileName, _parsedLinks, PwLines(), LinksPassphrase());
            MessageBox.Show(this, Lang.F("links_file_saved", dlg.FileName), Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadLinksFile()
    {
        using var dlg = new OpenFileDialog { Filter = "Links & passwords (*.idmlinks)|*.idmlinks" };
        if (dlg.ShowDialog() != DialogResult.OK) return;
        try
        {
            var data = LinksFileService.Load(dlg.FileName, LinksPassphrase());
            _parsedLinks = data.Links;
            _linksText.Text = LinkParser.GroupedText(data.Links);
            if (data.ArchivePasswords.Count > 0)
            {
                _pwText.Text = string.Join(Environment.NewLine, data.ArchivePasswords);
                try { _vault.Save(data.ArchivePasswords); } catch { }
            }
            _linksCountLabel.Text = Lang.F("links_count_fmt", data.Links.Count);
            MessageBox.Show(this, Lang.F("links_file_loaded", data.Links.Count), Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (CryptographicException)
        {
            MessageBox.Show(this, Lang.T("bk_wrong_pass"), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OnDragEnter(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true || e.Data?.GetDataPresent(DataFormats.Text) == true)
            e.Effect = DragDropEffects.Copy;
    }

    private void OnDragDrop(object? sender, DragEventArgs e)
    {
        try
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                string file = files[0];
                if (file.EndsWith(".idmlinks", StringComparison.OrdinalIgnoreCase))
                {
                    var data = LinksFileService.Load(file, LinksPassphrase());
                    _parsedLinks = data.Links;
                    _linksText.Text = LinkParser.GroupedText(data.Links);
                    if (data.ArchivePasswords.Count > 0)
                        _pwText.Text = string.Join(Environment.NewLine, data.ArchivePasswords);
                    _linksCountLabel.Text = Lang.F("links_count_fmt", data.Links.Count);
                }
                else
                {
                    _linksText.Text = File.ReadAllText(file);
                    RefreshParsed();
                }
                return;
            }
            if (e.Data?.GetData(DataFormats.Text) is string text)
            {
                _linksText.Text = text;
                RefreshParsed();
            }
        }
        catch (CryptographicException)
        {
            MessageBox.Show(this, Lang.T("bk_wrong_pass"), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
