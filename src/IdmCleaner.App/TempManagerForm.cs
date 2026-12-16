using System.ComponentModel;
using IdmCleaner.Core;

namespace IdmCleaner.App;

/// <summary>
/// Organizes IDM's temporary parts folder (TempPath\DwnlData).
/// Orphan and completed-leftover folders are safe to delete; incomplete folders
/// are resume data and are only removed together with their IDM list entry
/// (mirroring what IDM itself does when you delete an unfinished download).
/// </summary>
internal sealed class TempManagerForm : Form
{
    private readonly RegistryStore _store;
    private readonly BindingList<TempRow> _rows = new();

    private DataGridView _grid = null!;
    private Label _statusLabel = null!;
    private Label _countsLabel = null!;
    private Button _deleteFoldersButton = null!;
    private Button _deleteWithEntryButton = null!;
    private CheckBox _relaunchCheck = null!;

    private sealed class TempRow
    {
        public required TempFolderInfo Info { get; init; }
        public bool Selected { get; set; }
        public string FolderName => Info.FolderName;
        public string CategoryText => Info.Category switch
        {
            TempCategory.Orphan => Lang.T("temp_cat_orphan"),
            TempCategory.CompletedLeftover => Lang.T("temp_cat_completed"),
            _ => Lang.T("temp_cat_incomplete"),
        };
        public string EntryId => Info.EntryId ?? "-";
        public string SizeMb => (Info.SizeBytes / 1024d / 1024d).ToString("0.0");
        public int FileCount => Info.FileCount;
        public string LastWrite => Info.LastWrite.ToString("yyyy-MM-dd HH:mm");
    }

    public TempManagerForm(RegistryStore store)
    {
        _store = store;
        Text = Lang.T("temp_title");
        Width = 1080;
        Height = 620;
        MinimumSize = new Size(860, 480);
        Font = new Font("Tahoma", 9f);
        StartPosition = FormStartPosition.CenterParent;

        BuildUi();
        _ = LoadAsync();
    }

    private void BuildUi()
    {
        var top = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(10) };
        _statusLabel = new Label { Text = Lang.T("temp_scanning"), Location = new Point(12, 6), Width = 1020 };
        _countsLabel = new Label { Text = "", Location = new Point(12, 32), Width = 1020 };
        top.Controls.AddRange(new Control[] { _statusLabel, _countsLabel });

        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoGenerateColumns = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        };
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = "Selected", HeaderText = Lang.T("col_select"), Width = 55 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FolderName", HeaderText = Lang.T("col_temp_folder"), Width = 340, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "CategoryText", HeaderText = Lang.T("col_temp_category"), Width = 200, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "EntryId", HeaderText = Lang.T("col_temp_entryid"), Width = 110, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "SizeMb", HeaderText = Lang.T("col_size"), Width = 90, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "FileCount", HeaderText = Lang.T("col_temp_files"), Width = 90, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "LastWrite", HeaderText = Lang.T("col_temp_lastwrite"), Width = 150, ReadOnly = true });
        _grid.DataSource = _rows;
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _rows.Count || e.CellStyle == null) return;
            e.CellStyle.BackColor = _rows[e.RowIndex].Info.Category switch
            {
                TempCategory.Orphan => Color.FromArgb(255, 225, 225),
                TempCategory.CompletedLeftover => Color.FromArgb(255, 243, 205),
                _ => Color.FromArgb(232, 245, 232),
            };
        };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 62, Padding = new Padding(10) };
        _relaunchCheck = new CheckBox { Text = Lang.T("temp_relaunch"), Checked = true, AutoSize = true, Location = new Point(12, 18) };
        _deleteWithEntryButton = new Button
        {
            Text = Lang.T("temp_btn_delete_entry"),
            Location = new Point(330, 10),
            Width = 200,
            Height = 36,
            BackColor = Color.FromArgb(150, 100, 10),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        _deleteWithEntryButton.Click += (_, _) => DeleteFoldersAndEntries();
        _deleteFoldersButton = new Button
        {
            Text = Lang.T("temp_btn_delete_folders"),
            Location = new Point(540, 10),
            Width = 220,
            Height = 36,
            BackColor = Color.FromArgb(192, 45, 45),
            ForeColor = Color.White,
            Font = new Font("Tahoma", 9f, FontStyle.Bold),
        };
        _deleteFoldersButton.Click += (_, _) => DeleteSelectedFolders();
        var closeButton = new Button { Text = Lang.T("close"), Location = new Point(770, 10), Width = 100, Height = 36 };
        closeButton.Click += (_, _) => Close();
        bottom.Controls.AddRange(new Control[] { _relaunchCheck, _deleteWithEntryButton, _deleteFoldersButton, closeButton });

        Controls.Add(_grid);
        Controls.Add(top);
        Controls.Add(bottom);
        top.BringToFront();
        bottom.BringToFront();
    }

    private async Task LoadAsync()
    {
        try
        {
            string? tempRoot = _store.GetTempPath()
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IDM");
            var entries = await Task.Run(() => _store.ReadEntries(statusFilter: null));
            var statuses = entries.ToDictionary(e => e.Id, e => e.Status);
            var scanned = await Task.Run(() => TempScanner.Scan(tempRoot, statuses));
            foreach (var info in scanned)
            {
                _rows.Add(new TempRow
                {
                    Info = info,
                    Selected = info.Category != TempCategory.Incomplete,
                });
            }
            UpdateCounts();
            _statusLabel.Text = Lang.F("temp_path_status", Path.Combine(tempRoot, "DwnlData"));
        }
        catch (Exception ex)
        {
            _statusLabel.Text = Lang.F("temp_scan_error", ex.Message);
        }
    }

    private void UpdateCounts()
    {
        long SafeBytes(TempCategory c) => _rows.Where(r => r.Info.Category == c).Sum(r => r.Info.SizeBytes);
        int Count(TempCategory c) => _rows.Count(r => r.Info.Category == c);
        long reclaimable = SafeBytes(TempCategory.Orphan) + SafeBytes(TempCategory.CompletedLeftover);
        static string Gb(long bytes) => (bytes / 1024d / 1024d / 1024d).ToString("0.00");
        _countsLabel.Text = Lang.F("temp_counts",
            Count(TempCategory.Orphan), Gb(SafeBytes(TempCategory.Orphan)),
            Count(TempCategory.CompletedLeftover), Gb(SafeBytes(TempCategory.CompletedLeftover)),
            Count(TempCategory.Incomplete), Gb(SafeBytes(TempCategory.Incomplete)),
            Gb(reclaimable));
    }

    private bool CloseIdmIfRunning()
    {
        if (!IdmProcess.IsRunning()) return true;
        if (IdmProcess.TryCloseGracefully(8)) return true;
        var kill = MessageBox.Show(this,
            Lang.T("closeidm_question"),
            Lang.T("closeidm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (kill == DialogResult.Yes)
        {
            IdmProcess.Kill();
            return true;
        }
        MessageBox.Show(this, Lang.T("temp_aborted"));
        return false;
    }

    private bool TryDeleteFolder(TempRow row, List<string> failures)
    {
        try
        {
            Directory.Delete(row.Info.FolderPath, recursive: true);
            return true;
        }
        catch (Exception ex)
        {
            failures.Add($"{row.Info.FolderName}: {ex.Message}");
            return false;
        }
    }

    private void DeleteSelectedFolders()
    {
        var selected = _rows.Where(r => r.Selected).ToList();
        var eligible = selected.Where(r => r.Info.Category != TempCategory.Incomplete).ToList();
        int skippedIncomplete = selected.Count - eligible.Count;
        if (eligible.Count == 0)
        {
            MessageBox.Show(this, Lang.T("temp_none_safe"));
            return;
        }

        long bytes = eligible.Sum(r => r.Info.SizeBytes);
        var confirm = MessageBox.Show(this,
            Lang.F("temp_delete_confirm", eligible.Count, Math.Round(bytes / 1024d / 1024d),
                   skippedIncomplete > 0 ? Lang.F("temp_skipped_note", skippedIncomplete) : ""),
            Lang.T("temp_delete_confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        if (!CloseIdmIfRunning()) return;

        var failures = new List<string>();
        var done = new List<TempRow>();
        foreach (var row in eligible)
        {
            if (TryDeleteFolder(row, failures)) done.Add(row);
        }
        foreach (var row in done) _rows.Remove(row);
        UpdateCounts();

        if (failures.Count > 0)
        {
            MessageBox.Show(this, Lang.F("temp_deleted_errors", done.Count, string.Join("\n", failures.Take(5))),
                Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        else
        {
            MessageBox.Show(this, Lang.F("temp_deleted_done", done.Count));
        }

        if (_relaunchCheck.Checked && !IdmProcess.IsRunning())
            IdmProcess.StartDefault(_store.GetIdmExePath());
    }

    private void DeleteFoldersAndEntries()
    {
        var selected = _rows
            .Where(r => r.Selected && r.Info.Category == TempCategory.Incomplete && r.Info.EntryId != null)
            .ToList();
        if (selected.Count == 0)
        {
            MessageBox.Show(this, Lang.T("temp_none_incomplete"));
            return;
        }

        long bytes = selected.Sum(r => r.Info.SizeBytes);
        string backupDir = Path.Combine(AppContext.BaseDirectory, "backups",
            DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-tempentry");
        var confirm = MessageBox.Show(this,
            Lang.F("temp_delete_entry_confirm", selected.Count, Math.Round(bytes / 1024d / 1024d), backupDir),
            Lang.T("temp_delete_entry_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (confirm != DialogResult.Yes) return;

        try
        {
            _store.ExportBackup(selected.Select(r => r.Info.EntryId!).Distinct().ToList(), backupDir);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, Lang.F("temp_backup_failed", ex.Message), Lang.T("error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (!CloseIdmIfRunning()) return;

        var failures = new List<string>();
        var done = new List<TempRow>();
        foreach (var row in selected)
        {
            if (TryDeleteFolder(row, failures)) done.Add(row);
        }

        var deletedIds = _store.DeleteEntries(done.Select(r => r.Info.EntryId!).Distinct().ToList());
        File.WriteAllLines(Path.Combine(backupDir, "deleted_temp_entries.txt"),
            done.Select(r => $"{r.Info.EntryId}\t{r.Info.FolderPath}"));
        foreach (var row in done) _rows.Remove(row);
        UpdateCounts();

        MessageBox.Show(this,
            Lang.F("temp_entry_done", done.Count, deletedIds.Count, backupDir,
                   failures.Count > 0 ? Lang.F("temp_errors_part", string.Join("\n", failures.Take(5))) : ""),
            Lang.T("done"), MessageBoxButtons.OK, MessageBoxIcon.Information);

        if (_relaunchCheck.Checked)
            IdmProcess.StartDefault(_store.GetIdmExePath());
    }
}
