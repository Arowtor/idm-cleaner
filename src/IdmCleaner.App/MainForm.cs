using System.ComponentModel;
using System.Text;
using IdmCleaner.Core;

namespace IdmCleaner.App;

internal sealed class MainForm : Form
{
    private readonly RegistryStore _store = new();
    private readonly SettingsStore _settingsStore =
        new(Path.Combine(AppContext.BaseDirectory, "settings.json"));
    private readonly AppSettings _settings;
    private readonly ToolTip _tips = new();
    private readonly BindingList<Row> _allRows = new();
    private readonly BindingList<Row> _viewRows = new();

    private TextBox _rootText = null!;
    private Button _scanButton = null!;
    private ProgressBar _progress = null!;
    private Label _statusLabel = null!;
    private DataGridView _grid = null!;
    private ComboBox _filterCombo = null!;
    private Label _countsLabel = null!;
    private CheckBox _relaunchCheck = null!;
    private Button _deleteButton = null!;
    private Button _fixButton = null!;
    private Button _confirmButton = null!;
    private Button _csvButton = null!;
    private Button _autoButton = null!;
    private CheckBox _optAutoScan = null!;
    private CheckBox _optAllDrives = null!;
    private CheckBox _optAutoFix = null!;
    private CheckBox _optAutoTemp = null!;
    private CheckBox _optAutoDelete = null!;
    private CheckBox _optAutoGroup = null!;
    private ComboBox _langCombo = null!;
    private ComboBox _categoryCombo = null!;
    private List<CategoryInfo> _categories = new();

    private sealed class Row
    {
        public required IdmEntry Entry { get; init; }
        public required MatchResult Result { get; set; }
        public bool Selected { get; set; }
        public string Id => Entry.Id;
        public string FileName => Entry.DisplayName;
        public string Category => Result.Category switch
        {
            MatchCategory.Found => Lang.T("cat_found"),
            MatchCategory.FoundMoved => Lang.T("cat_moved"),
            MatchCategory.NotFound => Lang.T("cat_notfound"),
            _ => Lang.T("cat_suspicious"),
        };
        public string MatchedPath => Result.MatchedPath ?? "";
        public string SizeMb => Result.MatchedSize is long s
            ? (s / 1024d / 1024d).ToString("0.0")
            : Entry.FileSizeBytes > 0 ? (Entry.FileSizeBytes / 1024d / 1024d).ToString("0.0") : "";
        public string DateAdded => Entry.DateAdded ?? "";
        public string Reason
        {
            get
            {
                string text = !string.IsNullOrEmpty(Result.ReasonKey)
                    ? Lang.F(Result.ReasonKey!, Result.HitCount)
                    : Result.Reason;
                return Result.DiskNote != null ? $"{text} | {Result.DiskNote}" : text;
            }
        }
    }

    public MainForm()
    {
        _settings = _settingsStore.Load();
        Lang.Init(_settings.Language);
        Text = Lang.T("form_title");
        Width = 1180;
        Height = 680;
        MinimumSize = new Size(900, 500);
        Font = new Font("Tahoma", 9f);
        StartPosition = FormStartPosition.CenterScreen;

        BuildUi();
        SaveSettingsFromUi(); // materialize settings.json with current defaults
        RefreshCategories();

        var folders = _store.GetScanFolders();
        var existing = folders.Where(Directory.Exists).ToList();
        _rootText.Text = existing.Count > 0
            ? string.Join(";", existing)
            : (folders.Count > 0 ? string.Join(";", folders) : @"D:\Downloads");
        if (folders.Count == 0)
        {
            SetStatus(Lang.T("status_folders_notfound"));
        }
        else
        {
            SetStatus(Lang.F("status_folders_read", folders.Count, string.Join(";", folders)));
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (_settings.AutoScanOnStart)
        {
            BeginInvoke(() => { _ = ScanAsync(); });
        }
    }

    private void BuildUi()
    {
        var top = new Panel { Dock = DockStyle.Top, Height = 158, Padding = new Padding(10) };
        KeyPreview = true;
        var lblRoot = new Label { Text = Lang.T("lbl_root"), AutoSize = true, Location = new Point(12, 12) };
        _rootText = new TextBox { Location = new Point(150, 8), Width = 560 };
        var browse = new Button { Text = Lang.T("btn_browse"), Location = new Point(720, 7), Width = 110 };
        browse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = _rootText.Text };
            if (dlg.ShowDialog() == DialogResult.OK) _rootText.Text = dlg.SelectedPath;
        };
        var allDrives = new Button { Text = Lang.T("btn_alldrives"), Location = new Point(840, 7), Width = 150 };
        allDrives.Click += (_, _) =>
        {
            var current = _rootText.Text.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(r => r.TrimEnd('\\', '/')).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var added = FileIndex.AllFixedDriveRoots()
                .Where(r => !current.Contains(r.TrimEnd('\\', '/'))).ToList();
            if (added.Count == 0)
            {
                SetStatus(Lang.T("status_drives_already"));
                return;
            }
            _rootText.Text = string.Join(";", Roots().Concat(added));
            SetStatus(Lang.F("status_drives_added", string.Join(", ", added)));
        };
        _scanButton = new Button
        {
            Text = Lang.T("btn_scan"),
            Location = new Point(150, 40),
            Width = 130,
            Height = 34,
            Font = new Font("Tahoma", 10f, FontStyle.Bold),
        };
        _scanButton.Click += async (_, _) => await ScanAsync();

        _autoButton = new Button
        {
            Text = Lang.T("btn_auto"),
            Location = new Point(290, 38),
            Width = 195,
            Height = 38,
            BackColor = Color.FromArgb(46, 140, 60),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 10f, FontStyle.Bold),
        };
        _autoButton.Click += async (_, _) => await RunAutomationAsync();

        var helpButton = new Button { Text = Lang.T("btn_help"), Location = new Point(1040, 40), Width = 110, Height = 34 };
        helpButton.Click += (_, _) =>
        {
            using var h = new HelpForm();
            h.ShowDialog(this);
        };

        var tempButton = new Button { Text = Lang.T("btn_temp"), Location = new Point(1000, 7), Width = 160, Height = 28 };
        tempButton.Click += (_, _) =>
        {
            using var dlg = new TempManagerForm(_store);
            dlg.ShowDialog(this);
        };

        var lblFilter = new Label { Text = Lang.T("lbl_filter"), AutoSize = true, Location = new Point(495, 48) };
        _filterCombo = new ComboBox { Location = new Point(545, 44), Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
        _filterCombo.Items.AddRange(new object[] { Lang.T("filter_all"), Lang.T("filter_notfound"), Lang.T("filter_found"), Lang.T("filter_moved"), Lang.T("filter_suspicious") });
        _filterCombo.SelectedIndex = 0;
        _filterCombo.SelectedIndexChanged += (_, _) => ApplyFilter();

        _progress = new ProgressBar { Location = new Point(695, 46), Width = 230, Height = 20 };
        _statusLabel = new Label { Location = new Point(12, 134), Width = 1100, AutoSize = false };
        top.Controls.AddRange(new Control[] { lblRoot, _rootText, browse, allDrives, tempButton, _scanButton, _autoButton, helpButton, lblFilter, _filterCombo, _progress, _statusLabel });

        // Automation options (persisted in settings.json)
        CheckBox MakeOpt(string text, int x, int w, bool initial, string tip)
        {
            var c = new CheckBox
            {
                Text = text,
                Location = new Point(x, 76),
                Width = w,
                Checked = initial,
                Font = new Font("Tahoma", 8.5f),
            };
            _tips.SetToolTip(c, tip);
            c.CheckedChanged += (_, _) => SaveSettingsFromUi();
            top.Controls.Add(c);
            return c;
        }
        _optAutoScan = MakeOpt(Lang.T("opt_autoscan"), 150, 175, _settings.AutoScanOnStart, Lang.T("opt_autoscan_tip"));
        _optAllDrives = MakeOpt(Lang.T("opt_alldrives"), 330, 165, _settings.IncludeAllDrives, Lang.T("opt_alldrives_tip"));
        _optAutoFix = MakeOpt(Lang.T("opt_autofix"), 500, 170, _settings.Automation.FixMovedPaths, Lang.T("opt_autofix_tip"));
        _optAutoTemp = MakeOpt(Lang.T("opt_autotemp"), 675, 195, _settings.Automation.CleanSafeTemp, Lang.T("opt_autotemp_tip"));
        _optAutoDelete = MakeOpt(Lang.T("opt_autodelete"), 875, 155, _settings.Automation.DeleteNotFoundEntries, Lang.T("opt_autodelete_tip"));
        _optAutoGroup = MakeOpt(Lang.T("opt_autogroup"), 150, 320, _settings.Automation.AutoGroupBySource, Lang.T("opt_autogroup_tip"));
        _optAutoGroup.Location = new Point(150, 106);

        // Language selector (default English, Persian supported; restart to apply)
        {
            var lblLang = new Label { Text = Lang.T("lang_label"), AutoSize = true, Location = new Point(1032, 78) };
            _langCombo = new ComboBox { Location = new Point(1090, 74), Width = 82, DropDownStyle = ComboBoxStyle.DropDownList };
            _langCombo.Items.AddRange(new object[] { "English", "فارسی" });
            _langCombo.SelectedIndex = Lang.IsFa ? 1 : 0;
            _langCombo.SelectedIndexChanged += (_, _) =>
            {
                string code = _langCombo.SelectedIndex == 1 ? "fa" : "en";
                if (code == _settings.Language) return;
                _settings.Language = code;
                SaveSettingsFromUi();
                if (MessageBox.Show(this, Lang.T("lang_restart"), Lang.T("lang_restart_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    Application.Restart();
                }
            };
            top.Controls.Add(lblLang);
            top.Controls.Add(_langCombo);
        }

        // Tooltips (راهنمای شناور با نگه‌داشتن موس روی کنترل‌ها)
        _tips.SetToolTip(_rootText, Lang.T("tip_root"));
        _tips.SetToolTip(browse, Lang.T("tip_browse"));
        _tips.SetToolTip(allDrives, Lang.T("tip_alldrives"));
        _tips.SetToolTip(tempButton, Lang.T("tip_temp"));
        _tips.SetToolTip(_scanButton, Lang.T("tip_scan"));
        _tips.SetToolTip(_autoButton, Lang.T("tip_auto"));
        _tips.SetToolTip(helpButton, Lang.T("tip_help"));
        _tips.SetToolTip(_filterCombo, Lang.T("tip_filter"));

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = false,
            AutoGenerateColumns = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "Selected", HeaderText = Lang.T("col_select"), Width = 55 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Id", HeaderText = Lang.T("col_id"), Width = 70, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FileName", HeaderText = Lang.T("col_filename"), Width = 320, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Category", HeaderText = Lang.T("col_category"), Width = 90, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "MatchedPath", HeaderText = Lang.T("col_path"), Width = 380, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SizeMb", HeaderText = Lang.T("col_size"), Width = 80, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DateAdded", HeaderText = Lang.T("col_date"), Width = 150, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Reason", HeaderText = Lang.T("col_reason"), Width = 280, ReadOnly = true });
        _grid.DataSource = _viewRows;
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _viewRows.Count || e.CellStyle == null) return;
            var cat = _viewRows[e.RowIndex].Result.Category;
            e.CellStyle.BackColor = cat switch
            {
                MatchCategory.NotFound => Color.FromArgb(255, 225, 225),
                MatchCategory.Suspicious => Color.FromArgb(255, 243, 205),
                MatchCategory.FoundMoved => Color.FromArgb(217, 232, 255),
                _ => Color.FromArgb(232, 245, 232),
            };
        };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 98, Padding = new Padding(10) };
        _countsLabel = new Label { Text = Lang.T("counts_initial"), AutoSize = true, Location = new Point(12, 18) };
        _relaunchCheck = new CheckBox { Text = Lang.T("chk_relaunch"), Checked = true, AutoSize = true, Location = new Point(500, 16) };
        _csvButton = new Button { Text = Lang.T("btn_csv"), Location = new Point(600, 10), Width = 90, Height = 34 };
        _csvButton.Click += (_, _) => ExportCsv();
        _fixButton = new Button
        {
            Text = Lang.T("btn_fixpath"),
            Location = new Point(695, 10),
            Width = 140,
            Height = 34,
            BackColor = Color.FromArgb(35, 95, 180),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        _fixButton.Click += (_, _) => FixSelectedPaths();
        _confirmButton = new Button
        {
            Text = Lang.T("btn_confirm"),
            Location = new Point(840, 10),
            Width = 150,
            Height = 34,
            BackColor = Color.FromArgb(150, 100, 10),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        _confirmButton.Click += (_, _) => ConfirmSelectedSuspicious();
        _deleteButton = new Button
        {
            Text = Lang.T("btn_delete"),
            Location = new Point(995, 10),
            Width = 125,
            Height = 34,
            BackColor = Color.FromArgb(192, 45, 45),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        _deleteButton.Click += (_, _) => DeleteSelected();
        _tips.SetToolTip(_relaunchCheck, Lang.T("tip_relaunch"));
        _tips.SetToolTip(_csvButton, Lang.T("tip_csv"));
        _tips.SetToolTip(_fixButton, Lang.T("tip_fix"));
        _tips.SetToolTip(_confirmButton, Lang.T("tip_confirm"));
        _tips.SetToolTip(_deleteButton, Lang.T("tip_delete"));
        _tips.SetToolTip(_grid, Lang.T("tip_grid"));
        // Second row: backup/restore/links + in-IDM categories & queue priority
        var backupButton = new Button
        {
            Text = Lang.T("btn_backup_links"),
            Location = new Point(12, 54),
            Width = 240,
            Height = 32,
            BackColor = Color.FromArgb(60, 60, 60),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        backupButton.Click += (_, _) =>
        {
            using var dlg = new BackupForm();
            dlg.ShowDialog(this);
        };
        _tips.SetToolTip(backupButton, Lang.T("tip_backup_btn"));

        var catLbl = new Label { Text = Lang.T("cat_assign_lbl"), Location = new Point(262, 60), AutoSize = true };
        _categoryCombo = new ComboBox { Location = new Point(370, 56), Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
        var assignCatBtn = new Button { Text = Lang.T("btn_assign_cat"), Location = new Point(580, 54), Width = 150, Height = 32 };
        assignCatBtn.Click += (_, _) => AssignSelectedToCategory();
        var newCatBtn = new Button { Text = Lang.T("btn_new_cat"), Location = new Point(740, 54), Width = 130, Height = 32 };
        newCatBtn.Click += (_, _) => CreateCategoryDialog();
        var prioBtn = new Button
        {
            Text = Lang.T("btn_prio_high"),
            Location = new Point(868, 54),
            Width = 160,
            Height = 32,
            BackColor = Color.FromArgb(35, 95, 180),
            ForeColor = Color.White,
        };
        prioBtn.Click += (_, _) => SetSelectedPriorityHigh();
        var removeQueueBtn = new Button { Text = Lang.T("btn_remove_queue"), Location = new Point(1036, 54), Width = 142, Height = 32 };
        removeQueueBtn.Click += (_, _) => RemoveSelectedFromQueue();
        _tips.SetToolTip(_categoryCombo, Lang.T("tip_category_combo"));
        _tips.SetToolTip(assignCatBtn, Lang.T("tip_assign_cat"));
        _tips.SetToolTip(newCatBtn, Lang.T("tip_new_cat"));
        _tips.SetToolTip(prioBtn, Lang.T("tip_prio_high"));
        _tips.SetToolTip(removeQueueBtn, Lang.T("tip_remove_queue"));

        bottom.Controls.AddRange(new Control[] { _countsLabel, _relaunchCheck, _csvButton, _fixButton, _confirmButton, _deleteButton, backupButton, catLbl, _categoryCombo, assignCatBtn, newCatBtn, prioBtn, removeQueueBtn });

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(bottom);
        top.BringToFront();
        bottom.BringToFront();
    }

    private void SetStatus(string text) => _statusLabel.Text = text;

    private string[] Roots()
    {
        var list = _rootText.Text
            .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        if (_optAllDrives?.Checked == true)
        {
            foreach (string drive in FileIndex.AllFixedDriveRoots())
            {
                if (!list.Contains(drive, StringComparer.OrdinalIgnoreCase)) list.Add(drive);
            }
        }
        return list.ToArray();
    }

    private AutomationOptions CurrentOptions() => new()
    {
        FixMovedPaths = _optAutoFix.Checked,
        CleanSafeTemp = _optAutoTemp.Checked,
        DeleteNotFoundEntries = _optAutoDelete.Checked,
        AutoGroupBySource = _optAutoGroup.Checked,
    };

    private void SaveSettingsFromUi()
    {
        try
        {
            _settingsStore.Save(new AppSettings
            {
                Language = _langCombo?.SelectedIndex == 1 ? "fa" : "en",
                AutoScanOnStart = _optAutoScan.Checked,
                IncludeAllDrives = _optAllDrives.Checked,
                Automation = CurrentOptions(),
            });
        }
        catch { /* settings persistence is best-effort */ }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F1)
        {
            using var h = new HelpForm();
            h.ShowDialog(this);
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>
    /// One-click smart automation: scan (if needed), build a safe plan, confirm,
    /// backup, close IDM once, apply fixes/cleanup, relaunch, report.
    /// Suspicious entries are never touched automatically.
    /// </summary>
    private async Task RunAutomationAsync()
    {
        _autoButton.Enabled = false;
        _scanButton.Enabled = false;
        try
        {
            if (_allRows.Count == 0)
            {
                SetStatus(Lang.T("auto_initial_scan"));
                _scanButton.Enabled = true; // ScanAsync manages this button itself
                await ScanAsync();
                _scanButton.Enabled = false;
            }
            if (_allRows.Count == 0)
            {
                MessageBox.Show(this, Lang.T("auto_need_scan"));
                return;
            }

            SetStatus(Lang.T("auto_temp_scanning"));
            var options = CurrentOptions();
            var entriesAll = await Task.Run(() => _store.ReadEntries(statusFilter: null));
            var statuses = entriesAll.ToDictionary(e => e.Id, e => e.Status);
            string tempRoot = _store.GetTempPath()
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IDM");
            var temps = await Task.Run(() => TempScanner.Scan(tempRoot, statuses));
            var plan = AutomationPlanner.Build(
                _allRows.Select(r => (r.Entry.Id, r.Result)).ToList(), temps, options);

            // JDownloader-style packages: group by source host into IDM categories.
            var groupAssignments = new List<(SourceGroup Group, string Folder, string Mask)>();
            if (options.AutoGroupBySource)
            {
                var deleteSet = plan.DeleteEntryIds.ToHashSet();
                foreach (var group in SourceGrouper.GroupByHost(_allRows.Select(r => r.Entry)))
                {
                    var keptIds = group.EntryIds.Where(id => !deleteSet.Contains(id)).ToList();
                    if (keptIds.Count < 2) continue;
                    var firstRow = _allRows.First(r => r.Entry.Id == group.EntryIds[0]);
                    string folder = (firstRow.Entry.CategoryId != null
                            ? _store.GetCategoryFolder(firstRow.Entry.CategoryId.Value) : null)
                        ?? _store.GetDownloadFolder() ?? "";
                    var exts = keptIds
                        .Select(id => Path.GetExtension(_allRows.First(r => r.Entry.Id == id).Entry.DisplayName).TrimStart('.'))
                        .Where(e => !string.IsNullOrWhiteSpace(e))
                        .Distinct(StringComparer.OrdinalIgnoreCase);
                    string mask = exts.Any() ? string.Join(" ", exts) : "*";
                    groupAssignments.Add((new SourceGroup(group.Host, keptIds), folder, mask));
                }
            }
            int groupedEntryCount = groupAssignments.Sum(g => g.Group.EntryIds.Count);

            if (plan.IsEmpty && groupAssignments.Count == 0)
            {
                MessageBox.Show(this, Lang.T("auto_nothing"));
                return;
            }

            string summary = Lang.F("auto_summary",
                plan.FixEntryIds.Count, plan.DeleteEntryIds.Count,
                options.DeleteNotFoundEntries ? "" : Lang.T("auto_del_disabled"),
                plan.TempFoldersToDelete.Count, Math.Round(plan.TempBytesToFree / 1024d / 1024d));
            if (groupAssignments.Count > 0)
                summary += "\n" + Lang.F("auto_group_line", groupAssignments.Count, groupedEntryCount);
            if (MessageBox.Show(this, summary, Lang.T("auto_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
                DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-auto");
            Directory.CreateDirectory(backupDir);
            File.WriteAllLines(Path.Combine(backupDir, "temp_folders_deleted.txt"),
                plan.TempFoldersToDelete.Select(t => $"{t.FolderPath}\t{t.SizeBytes}"));

            var affected = plan.FixEntryIds.Concat(plan.DeleteEntryIds)
                .Concat(groupAssignments.SelectMany(g => g.Group.EntryIds)).Distinct().ToList();
            if (affected.Count > 0)
            {
                try
                {
                    SetStatus(Lang.T("status_backing_up"));
                    _store.ExportBackup(affected, backupDir);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, Lang.F("backup_failed", ex.Message), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            if (!CloseIdmIfRunning(backupDir)) return;

            var report = new List<string>
            {
                $"IDM Cleaner automation report - {DateTime.Now:O}",
                $"FixMovedPaths={options.FixMovedPaths} CleanSafeTemp={options.CleanSafeTemp} DeleteNotFound={options.DeleteNotFoundEntries}",
            };

            var rowById = _allRows.ToDictionary(r => r.Entry.Id);
            foreach (string id in plan.FixEntryIds)
            {
                var row = rowById[id];
                _store.FixPath(id, row.Result.MatchedPath!);
                row.Entry.ExpectedPath = row.Result.MatchedPath;
                row.Result = row.Result with { Category = MatchCategory.Found, Reason = Lang.T("auto_fix_reason"), ReasonKey = null, DiskNote = null };
                row.Selected = false;
                report.Add($"FIX\t{id}\t{row.Result.MatchedPath}");
            }

            foreach (var (group, folder, mask) in groupAssignments)
            {
                int catId = _store.CreateOrGetCategoryByName(group.Host, folder, mask);
                foreach (string gid in group.EntryIds) _store.SetCategory(gid, catId);
                report.Add($"GROUP\t{group.Host}\tcat={catId}\t{string.Join(",", group.EntryIds)}");
            }
            if (groupAssignments.Count > 0) RefreshCategories();

            if (plan.DeleteEntryIds.Count > 0)
            {
                var deleted = _store.DeleteEntries(plan.DeleteEntryIds);
                File.WriteAllLines(Path.Combine(backupDir, "deleted_ids.txt"), deleted);
                for (int i = _allRows.Count - 1; i >= 0; i--)
                {
                    if (deleted.Contains(_allRows[i].Entry.Id)) _allRows.RemoveAt(i);
                }
                report.Add($"DELETED\t{deleted.Count} entries");
            }

            int tempDeleted = 0;
            long tempBytes = 0;
            foreach (var t in plan.TempFoldersToDelete)
            {
                try
                {
                    Directory.Delete(t.FolderPath, recursive: true);
                    tempDeleted++;
                    tempBytes += t.SizeBytes;
                }
                catch (Exception ex)
                {
                    report.Add($"TEMP-FAILED\t{t.FolderPath}\t{ex.Message}");
                }
            }
            report.Add($"TEMP-DELETED\t{tempDeleted} folders\t{tempBytes} bytes");

            File.WriteAllLines(Path.Combine(backupDir, "automation-report.txt"), report);
            ApplyFilter();
            UpdateCounts();
            SetStatus(Lang.F("auto_done_status", backupDir));

            if (_relaunchCheck.Checked)
                IdmProcess.StartDefault(_store.GetIdmExePath());

            string doneBody = Lang.F("auto_done_body", plan.FixEntryIds.Count, plan.DeleteEntryIds.Count, tempDeleted, Math.Round(tempBytes / 1024d / 1024d), backupDir);
            if (groupAssignments.Count > 0)
                doneBody += "\n" + Lang.F("auto_group_line", groupAssignments.Count, groupedEntryCount);
            MessageBox.Show(this, doneBody,
                Lang.T("auto_done_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _autoButton.Enabled = true;
            _scanButton.Enabled = true;
        }
    }

    private async Task ScanAsync()
    {
        var roots = Roots();
        if (roots.Length == 0 || roots.Any(r => !Directory.Exists(r)))
        {
            MessageBox.Show(this, Lang.F("scan_invalid_folder", string.Join("\n", roots)),
                Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _scanButton.Enabled = false;
        _allRows.Clear();
        ApplyFilter();
        try
        {
            SetStatus(Lang.T("status_reading"));
            var entries = await Task.Run(() => _store.ReadEntries(statusFilter: 3));
            SetStatus(Lang.F("status_completed_count", entries.Count));

            _progress.Style = ProgressBarStyle.Marquee;
            var scanProgress = new Progress<int>(n => SetStatus(Lang.F("status_indexing", n)));
            var index = await Task.Run(() =>
                EverythingEs.TryBuild(roots, progress: scanProgress)
                ?? FileIndex.Build(roots, scanProgress));

            SetStatus(index.UsedEverythingIndex
                ? Lang.F("status_everything", index.TotalFiles)
                : Lang.F("status_parallel", index.TotalFiles));

            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Minimum = 0;
            _progress.Maximum = Math.Max(entries.Count, 1);
            IProgress<int> classifyProgress = new Progress<int>(i => _progress.Value = Math.Min(i, _progress.Maximum));

            var results = await Task.Run(() =>
            {
                var list = new List<Row>(entries.Count);
                for (int i = 0; i < entries.Count; i++)
                {
                    var r = Matcher.Classify(entries[i], index);
                    list.Add(new Row { Entry = entries[i], Result = r, Selected = r.Category == MatchCategory.NotFound });
                    if (i % 200 == 0) classifyProgress.Report(i);
                }
                return list;
            });

            foreach (var row in results) _allRows.Add(row);
            ApplyFilter();
            UpdateCounts();
            SetStatus(index.UsedEverythingIndex ? Lang.T("status_done_everything") : Lang.T("status_done"));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetStatus(Lang.T("status_error_occurred"));
        }
        finally
        {
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = 0;
            _scanButton.Enabled = true;
        }
    }

    private void ApplyFilter()
    {
        _viewRows.Clear();
        int f = _filterCombo?.SelectedIndex ?? 0;
        foreach (var row in _allRows)
        {
            bool show = f switch
            {
                1 => row.Result.Category == MatchCategory.NotFound,
                2 => row.Result.Category == MatchCategory.Found,
                3 => row.Result.Category == MatchCategory.FoundMoved,
                4 => row.Result.Category == MatchCategory.Suspicious,
                _ => true,
            };
            if (show) _viewRows.Add(row);
        }
    }

    private void UpdateCounts()
    {
        int found = _allRows.Count(r => r.Result.Category == MatchCategory.Found);
        int moved = _allRows.Count(r => r.Result.Category == MatchCategory.FoundMoved);
        int notFound = _allRows.Count(r => r.Result.Category == MatchCategory.NotFound);
        int suspicious = _allRows.Count(r => r.Result.Category == MatchCategory.Suspicious);
        int selected = _allRows.Count(r => r.Selected);
        _countsLabel.Text = Lang.F("counts_format", _allRows.Count, found, moved, notFound, suspicious, selected);
    }

    private void ExportCsv()
    {
        if (_allRows.Count == 0) { MessageBox.Show(this, Lang.T("export_first")); return; }
        using var dlg = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"idm-report-{DateTime.Now:yyyyMMdd-HHmmss}.csv",
        };
        if (dlg.ShowDialog() != DialogResult.OK) return;

        var sb = new StringBuilder();
        sb.AppendLine("Id,FileName,Category,MatchedPath,SizeBytes,DateAdded,Reason");
        foreach (var row in _allRows)
        {
            sb.AppendLine(string.Join(",", new[]
            {
                Csv(row.Entry.Id), Csv(row.Entry.DisplayName), Csv(row.Result.Category.ToString()),
                Csv(row.Result.MatchedPath ?? ""), Csv(row.Result.MatchedSize?.ToString() ?? row.Entry.FileSizeBytes.ToString()),
                Csv(row.Entry.DateAdded ?? ""), Csv(row.Result.Reason),
            }));
        }
        File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
        MessageBox.Show(this, Lang.F("export_saved", dlg.FileName));
    }

    private static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";

    /// <summary>Closes IDM if running (asks before force-kill). False = caller must abort.</summary>
    private bool CloseIdmIfRunning(string backupDir)
    {
        if (!IdmProcess.IsRunning()) return true;
        SetStatus(Lang.T("closeidm_status"));
        if (IdmProcess.TryCloseGracefully(8)) return true;
        var kill = MessageBox.Show(this,
            Lang.T("closeidm_question"),
            Lang.T("closeidm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (kill == DialogResult.Yes)
        {
            IdmProcess.Kill();
            return true;
        }
        MessageBox.Show(this, Lang.F("closeidm_aborted", backupDir));
        return false;
    }

    private void FixSelectedPaths()
    {
        var moved = _allRows
            .Where(r => r.Selected && r.Result.Category == MatchCategory.FoundMoved && r.Result.MatchedPath != null)
            .ToList();
        if (moved.Count == 0)
        {
            MessageBox.Show(this, Lang.T("fix_none"));
            return;
        }

        string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
            DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-fixpath");
        var confirm = MessageBox.Show(this,
            Lang.F("fix_confirm", moved.Count, backupDir),
            Lang.T("fix_confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        try
        {
            SetStatus(Lang.T("status_backing_up"));
            _store.ExportBackup(moved.Select(r => r.Entry.Id).ToList(), backupDir);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("backup_failed", ex.Message), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!CloseIdmIfRunning(backupDir)) return;

        var fixedLines = new List<string>();
        try
        {
            foreach (var row in moved)
            {
                string path = row.Result.MatchedPath!;
                _store.FixPath(row.Entry.Id, path);
                row.Entry.ExpectedPath = path;
                row.Result = row.Result with
                {
                    Category = MatchCategory.Found,
                    Reason = Lang.T("fix_reason_done"),
                    ReasonKey = null,
                    DiskNote = null,
                };
                row.Selected = false;
                fixedLines.Add($"{row.Entry.Id}\t{path}");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("fix_error", ex.Message, backupDir),
                Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            ApplyFilter(); UpdateCounts();
            return;
        }

        File.WriteAllLines(Path.Combine(backupDir, "fixed_paths.txt"), fixedLines);
        ApplyFilter();
        UpdateCounts();
        SetStatus(Lang.F("fix_done_status", fixedLines.Count));

        if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());

        MessageBox.Show(this,
            Lang.F("fix_done_body", fixedLines.Count, backupDir),
            Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ConfirmSelectedSuspicious()
    {
        var rows = _allRows
            .Where(r => r.Selected && r.Result.Category == MatchCategory.Suspicious && r.Result.MatchedPath != null)
            .ToList();
        if (rows.Count == 0)
        {
            MessageBox.Show(this, Lang.T("confirm_none"));
            return;
        }

        string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
            DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-confirm");
        var confirm = MessageBox.Show(this,
            Lang.F("confirm_body", rows.Count, backupDir),
            Lang.T("confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        try
        {
            SetStatus(Lang.T("status_backing_up"));
            _store.ExportBackup(rows.Select(r => r.Entry.Id).ToList(), backupDir);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("backup_failed", ex.Message), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!CloseIdmIfRunning(backupDir)) return;

        var lines = new List<string>();
        try
        {
            foreach (var row in rows)
            {
                string path = row.Result.MatchedPath!;
                long size = row.Result.MatchedSize ?? row.Entry.FileSizeBytes;
                _store.FixSuspicious(row.Entry.Id, path, size);
                row.Entry.ExpectedPath = path;
                row.Entry.FileSizeBytes = size;
                row.Result = row.Result with
                {
                    Category = MatchCategory.Found,
                    Reason = Lang.T("confirm_reason_done"),
                    ReasonKey = null,
                    DiskNote = null,
                };
                row.Selected = false;
                lines.Add($"{row.Entry.Id}\t{path}\t{size}");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("fix_error", ex.Message, backupDir),
                Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            ApplyFilter(); UpdateCounts();
            return;
        }

        File.WriteAllLines(Path.Combine(backupDir, "confirmed_suspicious.txt"), lines);
        ApplyFilter();
        UpdateCounts();
        SetStatus(Lang.F("confirm_done_status", lines.Count));

        if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());

        MessageBox.Show(this,
            Lang.F("confirm_done_body", lines.Count, backupDir),
            Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void DeleteSelected()
    {
        // FoundMoved rows are fixable, never trash: the delete action ignores them.
        var selected = _allRows
            .Where(r => r.Selected && r.Result.Category != MatchCategory.FoundMoved)
            .Select(r => r.Entry.Id).ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, Lang.T("delete_none"));
            return;
        }

        string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
            DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        var confirm = MessageBox.Show(this,
            Lang.F("delete_confirm", selected.Count, backupDir),
            Lang.T("delete_confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        List<string> backups;
        try
        {
            SetStatus(Lang.T("status_backing_up"));
            backups = _store.ExportBackup(selected, backupDir);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("backup_failed", ex.Message), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!CloseIdmIfRunning(backupDir)) return;

        List<string> deleted;
        try
        {
            deleted = _store.DeleteEntries(selected);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("delete_error", ex.Message, backupDir),
                Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        File.WriteAllLines(Path.Combine(backupDir, "deleted_ids.txt"), deleted);
        for (int i = _allRows.Count - 1; i >= 0; i--)
        {
            if (deleted.Contains(_allRows[i].Entry.Id)) _allRows.RemoveAt(i);
        }
        ApplyFilter();
        UpdateCounts();
        SetStatus(Lang.F("delete_done_status", deleted.Count));

        if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());

        MessageBox.Show(this,
            Lang.F("delete_done_body", deleted.Count, backupDir),
            Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ---------- In-IDM categories & queue (registry-level, spikes passed) ----------

    private void RefreshCategories()
    {
        try
        {
            _categories = _store.GetCategories();
            _categoryCombo.Items.Clear();
            foreach (var c in _categories) _categoryCombo.Items.Add(c.Name);
            if (_categoryCombo.Items.Count > 0) _categoryCombo.SelectedIndex = 0;
        }
        catch { /* categories are best-effort */ }
    }

    private List<Row> SelectedRows() => _allRows.Where(r => r.Selected).ToList();

    /// <summary>Backup of affected entries (+queue) then close IDM. Null = abort.</summary>
    private string? BackupAndCloseIdm(IReadOnlyList<string> ids, string suffix)
    {
        string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
            DateTime.Now.ToString("yyyyMMdd-HHmmss") + suffix);
        try
        {
            Directory.CreateDirectory(backupDir);
            if (ids.Count > 0) _store.ExportBackup(ids, backupDir);
            try { _store.ExportQueueBackup(backupDir); } catch { /* queue may not exist */ }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("backup_failed", ex.Message), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return null;
        }
        if (!CloseIdmIfRunning(backupDir)) return null;
        return backupDir;
    }

    private void AssignSelectedToCategory()
    {
        var rows = SelectedRows();
        if (rows.Count == 0 || _categoryCombo.SelectedIndex < 0 || _categoryCombo.SelectedIndex >= _categories.Count)
        {
            MessageBox.Show(this, Lang.T("no_selection"));
            return;
        }
        var cat = _categories[_categoryCombo.SelectedIndex];
        var confirm = MessageBox.Show(this,
            Lang.F("cat_confirm_fmt", rows.Count, cat.Name),
            Lang.T("confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        var ids = rows.Select(r => r.Entry.Id).ToList();
        if (BackupAndCloseIdm(ids, "-category") == null) return;
        try
        {
            foreach (string id in ids) _store.SetCategory(id, cat.Id);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());
        SetStatus(Lang.F("cat_assigned_fmt", ids.Count, cat.Name));
        MessageBox.Show(this, Lang.F("cat_assigned_fmt", ids.Count, cat.Name), Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void SetSelectedPriorityHigh()
    {
        var rows = SelectedRows();
        if (rows.Count == 0)
        {
            MessageBox.Show(this, Lang.T("no_selection"));
            return;
        }
        var ids = rows.Select(r => r.Entry.Id).ToList();
        if (BackupAndCloseIdm(ids, "-queue") == null) return;
        try
        {
            _store.MoveEntriesToQueueFront(ids);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());
        SetStatus(Lang.F("prio_high_done", ids.Count));
        MessageBox.Show(this, Lang.F("prio_high_done", ids.Count), Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void RemoveSelectedFromQueue()
    {
        var rows = SelectedRows();
        if (rows.Count == 0)
        {
            MessageBox.Show(this, Lang.T("no_selection"));
            return;
        }
        var ids = rows.Select(r => r.Entry.Id).ToList();
        if (BackupAndCloseIdm(ids, "-queue") == null) return;
        try
        {
            _store.RemoveFromQueue(ids);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());
        SetStatus(Lang.F("prio_remove_done", ids.Count));
        MessageBox.Show(this, Lang.F("prio_remove_done", ids.Count), Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void CreateCategoryDialog()
    {
        using var dlg = new Form
        {
            Text = Lang.T("btn_new_cat"),
            Width = 520,
            Height = 230,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
        };
        var lblName = new Label { Text = Lang.T("cat_name_lbl"), Location = new Point(14, 16), AutoSize = true };
        var txtName = new TextBox { Location = new Point(150, 13), Width = 340 };
        var lblFolder = new Label { Text = Lang.T("cat_folder_lbl"), Location = new Point(14, 52), AutoSize = true };
        var txtFolder = new TextBox { Location = new Point(150, 49), Width = 270 };
        var browse = new Button { Text = "...", Location = new Point(428, 47), Width = 62, Height = 28 };
        browse.Click += (_, _) =>
        {
            using var fb = new FolderBrowserDialog();
            if (fb.ShowDialog() == DialogResult.OK) txtFolder.Text = fb.SelectedPath;
        };
        var lblMask = new Label { Text = Lang.T("cat_mask_lbl"), Location = new Point(14, 88), AutoSize = true };
        var txtMask = new TextBox { Location = new Point(150, 85), Width = 340, Text = "zip rar 7z" };
        var ok = new Button { Text = Lang.T("btn_ok"), Location = new Point(300, 130), Width = 90, Height = 32, DialogResult = DialogResult.OK };
        var cancel = new Button { Text = Lang.T("btn_cancel"), Location = new Point(400, 130), Width = 90, Height = 32, DialogResult = DialogResult.Cancel };
        dlg.Controls.AddRange(new Control[] { lblName, txtName, lblFolder, txtFolder, browse, lblMask, txtMask, ok, cancel });
        dlg.AcceptButton = ok;
        dlg.CancelButton = cancel;
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        string name = txtName.Text.Trim();
        string folder = txtFolder.Text.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(folder))
        {
            MessageBox.Show(this, Lang.T("no_selection"));
            return;
        }

        string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
            DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-newcat");
        Directory.CreateDirectory(backupDir);
        if (!CloseIdmIfRunning(backupDir)) return;
        try
        {
            int id = _store.CreateCategory(name, folder, txtMask.Text.Trim());
            RefreshCategories();
            if (_relaunchCheck.Checked) IdmProcess.StartDefault(_store.GetIdmExePath());
            MessageBox.Show(this, Lang.F("cat_created_fmt", name, id), Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
