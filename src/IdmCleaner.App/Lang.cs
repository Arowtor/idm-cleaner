namespace IdmCleaner.App;

/// <summary>
/// UI localization. Default language is English; Persian is supported and
/// selectable in the UI (language choice is saved in settings.json).
/// Missing keys fall back to English, then to the key name itself.
/// </summary>
internal static class Lang
{
    public static bool IsFa { get; private set; }

    public static void Init(string? code) => IsFa = string.Equals(code, "fa", StringComparison.OrdinalIgnoreCase);

    public static string T(string key)
    {
        if (IsFa && Fa.TryGetValue(key, out var fa)) return fa;
        if (En.TryGetValue(key, out var en)) return en;
        return key;
    }

    public static string F(string key, params object[] args) => string.Format(T(key), args);

    private static readonly Dictionary<string, string> En = new()
    {
        ["form_title"] = "IDM Cleaner — Remove missing download records from the IDM list",
        ["cat_found"] = "Found",
        ["cat_moved"] = "Elsewhere",
        ["cat_notfound"] = "NotFound",
        ["cat_suspicious"] = "Suspicious",
        ["status_folders_notfound"] = "Could not read IDM folders; enter paths manually (separated by ';').",
        ["status_folders_read"] = "IDM folders read ({0} folders: main + categories): {1}",
        ["lbl_root"] = "IDM folders (main + categories):",
        ["btn_browse"] = "Browse...",
        ["btn_alldrives"] = "Add all drives",
        ["btn_scan"] = "Start scan",
        ["btn_auto"] = "Smart auto-run",
        ["btn_help"] = "Help (F1)",
        ["btn_temp"] = "IDM temp manager",
        ["lbl_filter"] = "Show:",
        ["filter_all"] = "All",
        ["filter_notfound"] = "NotFound only",
        ["filter_found"] = "Found only",
        ["filter_moved"] = "Moved only",
        ["filter_suspicious"] = "Suspicious only",
        ["opt_autoscan"] = "Auto-scan on startup",
        ["opt_alldrives"] = "Include all drives",
        ["opt_autofix"] = "Auto-fix safe paths",
        ["opt_autotemp"] = "Auto-clean safe temp",
        ["opt_autodelete"] = "Auto-delete missing",
        ["opt_autogroup"] = "Auto-group by source (IDM categories)",
        ["opt_autogroup_tip"] = "In auto-run: downloads from the same host are grouped into an IDM category (created if needed) — JDownloader-style packages, visible inside IDM.",
        ["auto_group_line"] = "Auto-group by source: {0} groups, {1} entries assigned to IDM categories",
        ["opt_autoscan_tip"] = "Start scanning automatically when the app opens.",
        ["opt_alldrives_tip"] = "Every scan also walks all fixed drives (more complete, slower).",
        ["opt_autofix_tip"] = "In auto-run: fix stored paths of blue (elsewhere) records whose file matched exactly by name and size.",
        ["opt_autotemp_tip"] = "In auto-run: delete orphan and completed-leftover temp folders. Incomplete temp folders are never auto-deleted.",
        ["opt_autodelete_tip"] = "In auto-run: also remove NotFound records from the IDM list. Off by default; only enable after reviewing the grid. A backup is always taken first.",
        ["tip_root"] = "Download folders extracted from IDM itself (main + categories: Music, Video, Pictures, Programs...). Separate with ';' and add your own folders.",
        ["tip_browse"] = "Add a custom folder to the scan.",
        ["tip_alldrives"] = "Add the root of every fixed drive to the scan; for files you moved manually to another drive.",
        ["tip_temp"] = "Organize IDM's temp folder (DwnlData): delete orphan/leftover folders, view incomplete ones.",
        ["tip_scan"] = "Read IDM list + scan folders + match files against the list (usually a few seconds).",
        ["tip_auto"] = "Do all safe work in one click: fix sure paths + clean safe temp folders (+ delete missing only if that option is on). Shows a summary and asks for confirmation first. Suspicious entries are never touched automatically.",
        ["tip_help"] = "Open the user guide (F1 does the same).",
        ["tip_filter"] = "Show only one category of results.",
        ["tip_grid"] = "Green = Found at its stored path | Blue = found elsewhere (fixable) | Yellow = Suspicious (needs review) | Red = NotFound. Ticking a row selects it for the actions below.",
        ["col_select"] = "Select",
        ["col_id"] = "ID",
        ["col_filename"] = "File name",
        ["col_category"] = "Status",
        ["col_path"] = "Found path",
        ["col_size"] = "Size MB",
        ["col_date"] = "Download date",
        ["col_reason"] = "Notes",
        ["counts_initial"] = "No scan yet.",
        ["counts_format"] = "Total {0} · Found {1} · Moved {2} · Missing {3} · Suspicious {4} · Selected {5}",
        ["chk_relaunch"] = "Relaunch IDM",
        ["btn_csv"] = "Export CSV",
        ["btn_fixpath"] = "Fix path in IDM",
        ["btn_confirm"] = "Confirm & fix",
        ["btn_delete"] = "Delete from list",
        ["tip_relaunch"] = "Reopen IDM after deleting/fixing.",
        ["tip_csv"] = "Save scan results to a CSV file (open in Excel).",
        ["tip_fix"] = "For ticked blue rows: replace the stored path inside IDM with the file's real path (with .reg backup).",
        ["tip_confirm"] = "For ticked yellow rows you verified yourself: stored path and recorded size are updated to the disk file (with backup).",
        ["tip_delete"] = "Remove ticked records from the IDM list (with .reg backup). Real files on disk are NOT deleted. Blue rows are never deleted by this button.",
        ["close"] = "Close",
        ["error"] = "Error",
        ["done"] = "Done",
        ["status_drives_already"] = "All drives are already in the scan list.",
        ["status_drives_added"] = "Drives added to scan: {0} — scanning whole drives may take minutes.",
        ["lang_label"] = "Language:",
        ["lang_restart"] = "Language changed. Restart the app to apply it?",
        ["lang_restart_title"] = "Language",
        ["auto_initial_scan"] = "Initial scan for automation...",
        ["auto_need_scan"] = "Run a scan first so there is data to automate.",
        ["auto_temp_scanning"] = "Scanning IDM temp folder for the automation plan...",
        ["auto_nothing"] = "Nothing to do automatically.\nSuspicious entries are never touched automatically; review them in the grid and fix with \"Confirm & fix\".",
        ["auto_summary"] = "Fix paths: {0} entries\nDelete from list: {1} missing entries{2}\nTemp cleanup: {3} folders ({4} MB freed)\n\nA backup is taken before any change and IDM will be closed (reopened afterwards).\nRun automation?",
        ["auto_del_disabled"] = " (disabled)",
        ["auto_title"] = "Smart auto-run",
        ["status_backing_up"] = "Backing up selected records...",
        ["backup_failed"] = "Backup failed; nothing will change:\n{0}",
        ["auto_fix_reason"] = "Path fixed by automation",
        ["auto_done_status"] = "Automation finished. Report: {0}",
        ["auto_done_body"] = "Done:\n• Paths fixed: {0}\n• Removed from list: {1}\n• Temp folders deleted: {2} ({3} MB)\n\nBackup & report:\n{4}",
        ["auto_done_title"] = "Automation finished",
        ["scan_invalid_folder"] = "Invalid download folder(s):\n{0}",
        ["status_reading"] = "Reading completed downloads from IDM...",
        ["status_completed_count"] = "Completed downloads in IDM list: {0} — scanning folders...",
        ["status_indexing"] = "Indexing files... {0} files",
        ["status_everything"] = "Used the ready Everything index ({0} files) — matching...",
        ["status_parallel"] = "Parallel scan done ({0} files indexed) — matching...",
        ["status_done_everything"] = "Scan finished (Everything index).",
        ["status_done"] = "Scan finished.",
        ["status_error_occurred"] = "An error occurred.",
        ["export_first"] = "Run a scan first.",
        ["export_saved"] = "Saved to:\n{0}",
        ["closeidm_status"] = "Closing IDM...",
        ["closeidm_question"] = "IDM did not close (it usually hides in the tray). Force-close it?\n(Active downloads will stop)",
        ["closeidm_title"] = "IDM is still running",
        ["closeidm_aborted"] = "Operation cancelled. Nothing changed.\nBackup was saved at:\n{0}",
        ["fix_none"] = "No \"moved\" record is selected.\nTick the blue rows (found elsewhere) first.",
        ["fix_confirm"] = "{0} found records live at a different path.\n\nTheir stored path inside IDM will be replaced with the real file path.\nA backup is taken first at:\n{1}\n\nIDM must be closed to fix paths; the app will close it.\nContinue?",
        ["fix_confirm_title"] = "Confirm path fix in IDM",
        ["fix_reason_done"] = "Path inside IDM was fixed",
        ["fix_error"] = "Error while fixing:\n{0}\n\nBackup is safe at:\n{1}",
        ["fix_done_status"] = "Done: paths of {0} files were fixed inside IDM.",
        ["fix_done_body"] = "{0} paths inside IDM were fixed.\n\n.reg backup at:\n{1}",
        ["confirm_none"] = "No \"suspicious\" record is selected.\nTick yellow rows after reviewing the Notes column (size and file creation date).",
        ["confirm_body"] = "{0} suspicious records will be fixed with your confirmation:\nStored path and recorded size will match the found disk file.\n\nA backup is taken first at:\n{1}\n\nIDM must be closed to fix them; the app will close it.\nContinue?",
        ["confirm_title"] = "Confirm suspicious entries",
        ["confirm_reason_done"] = "Manually confirmed; path and size fixed",
        ["confirm_done_status"] = "Done: {0} suspicious records were fixed by manual confirmation.",
        ["confirm_done_body"] = "{0} suspicious records were fixed.\n\n.reg backup at:\n{1}",
        ["delete_none"] = "No deletable record is selected.\n(Blue \"elsewhere\" records are fixed with the path button, not deleted.)",
        ["delete_confirm"] = "{0} records will be removed from the IDM list.\n\nA backup is taken first at:\n{1}\n\nIDM must be closed to delete; the app will close it.\nFiles on disk are NOT touched.\n\nContinue?",
        ["delete_confirm_title"] = "Confirm removal from IDM list",
        ["delete_error"] = "Error while deleting:\n{0}\n\nBackup is safe at:\n{1}",
        ["delete_done_status"] = "Done: {0} records were removed from the IDM list.",
        ["delete_done_body"] = "{0} records were removed from the IDM list.\n\n.reg backup at:\n{1}\n\nTo restore, double-click those files (Registry Editor).",
        ["temp_title"] = "IDM temp folder manager (DwnlData)",
        ["temp_scanning"] = "Scanning IDM temp folder...",
        ["temp_path_status"] = "Temp folder: {0}",
        ["temp_scan_error"] = "Scan error: {0}",
        ["temp_counts"] = "Orphan: {0} folders ({1} GB) | Completed leftover: {2} ({3} GB) | Incomplete (kept): {4} ({5} GB) | Safe to reclaim: {6} GB",
        ["temp_cat_orphan"] = "Orphan (no entry)",
        ["temp_cat_completed"] = "Completed leftover",
        ["temp_cat_incomplete"] = "Incomplete (resume data)",
        ["col_temp_folder"] = "Temp folder name",
        ["col_temp_category"] = "Category",
        ["col_temp_entryid"] = "IDM entry ID",
        ["col_temp_files"] = "Files",
        ["col_temp_lastwrite"] = "Last modified",
        ["temp_relaunch"] = "Relaunch IDM after the operation",
        ["temp_btn_delete_folders"] = "Delete selected folders",
        ["temp_btn_delete_entry"] = "Delete folder + IDM entry",
        ["temp_aborted"] = "Operation cancelled. Nothing was deleted.",
        ["temp_none_safe"] = "No safe folder is selected.\nIncomplete folders are resume data and are not deleted by this button.",
        ["temp_delete_confirm"] = "{0} temp folders ({1} MB) will be deleted.{2}\n\nContinue?",
        ["temp_skipped_note"] = "\n{0} selected incomplete folder(s) were intentionally skipped.",
        ["temp_delete_confirm_title"] = "Confirm temp folder deletion",
        ["temp_deleted_errors"] = "{0} folders deleted.\nFailures:\n{1}",
        ["temp_deleted_done"] = "{0} folders deleted and space freed.",
        ["temp_none_incomplete"] = "No incomplete folder is selected.\nTick the green (incomplete) rows first.",
        ["temp_delete_entry_confirm"] = "{0} incomplete folders ({1} MB) will be deleted together with their IDM entries.\nResuming those downloads will no longer be possible (exactly like deleting from IDM itself).\n\nA backup of the entries is taken first at:\n{2}\n\nContinue?",
        ["temp_delete_entry_title"] = "Delete folder + IDM entry",
        ["temp_backup_failed"] = "Backup failed; nothing will be deleted:\n{0}",
        ["temp_entry_done"] = "{0} folders and {1} IDM entries were deleted.\n\nEntry backup:\n{2}{3}",
        ["temp_errors_part"] = "\n\nFailures:\n{0}",
        ["reason_stored_ok"] = "Present at IDM's stored path",
        ["reason_stored_size_mismatch"] = "At IDM's stored path but size differs from the record",
        ["reason_notfound"] = "Not found in scanned folders",
        ["reason_moved"] = "Found at another path; IDM path can be fixed",
        ["reason_diff_name"] = "Same-size file with a different name found; not safe to auto-fix",
        ["reason_size_mismatch"] = "Same-name file exists but size differs from the IDM record",
        ["reason_moved_nameonly"] = "Found by name at another path (record size unknown); IDM path can be fixed",
        ["reason_found_size"] = "Found (exact size match)",
        ["reason_found_size_many"] = "Found (exact size match; {0} same-name files)",
        ["reason_found_nameonly"] = "Found (record size unknown; matched by name)",
        ["no_selection"] = "Nothing selected. Tick rows first.",
        ["tip_backup_btn"] = "Full backup/restore (.idmbak), separate links+passwords file, local password vault, and sending links to IDM.",
        ["tip_category_combo"] = "IDM categories (from IDM itself). Assign ticked entries to the selected category — they then appear under it inside IDM.",
        ["tip_assign_cat"] = "Move ticked entries to the selected IDM category (with backup; IDM closed during the move).",
        ["tip_new_cat"] = "Create a new category inside IDM (name + folder + extensions).",
        ["tip_prio_high"] = "Move ticked entries to the FRONT of IDM's queue so they download first when the queue runs. Priority only applies in queue mode.",
        ["tip_remove_queue"] = "Remove ticked entries from IDM's queue.",
        ["cat_confirm_fmt"] = "Move {0} entries to IDM category \"{1}\"?\nA backup is taken first and IDM will be closed during the move.",
        ["btn_backup_links"] = "Backup / Restore / Links",
        ["tab_backup"] = "Backup & Restore",
        ["tab_links"] = "Links & Passwords",
        ["bk_pass_enable"] = "Backup passphrase (optional)",
        ["bk_include_temp"] = "Include temp parts (DwnlData) — can be many GB",
        ["bk_include_data"] = "Include IDM data files",
        ["bk_create_btn"] = "Create full backup (.idmbak)",
        ["bk_done_backup"] = "Backup created:\n{0}\nEntries: {1} | Passwords encrypted: {2}",
        ["bk_select_backup"] = "Select backup file (.idmbak)",
        ["bk_inspect_fmt"] = "Created: {0}\nEntries: {1} | Passwords encrypted: {2} | Temp included: {3}",
        ["bk_restore_btn"] = "Restore this backup into IDM",
        ["bk_wrong_pass"] = "Wrong passphrase or corrupted backup. Nothing was changed.",
        ["bk_restore_done"] = "Restore finished:\n• Entries: {0}\n• Data files restored: {1}\n• Archive passwords imported: {2}\n• Paths remapped to current IDM folders: {4}\n\nSafety backup of previous state:\n{3}",
        ["bk_remap_current"] = "Use current IDM folders (remap backup paths)",
        ["bk_remap_tip"] = "When on (default), main/category/temp paths from the backup are remapped onto THIS machine's current IDM folders, and every entry's stored path is adjusted to match. Turn off to restore backup paths verbatim.",
        ["bk_prebackup_failed"] = "Safety backup of the current state failed; restore aborted:\n{0}",
        ["bk_need_file"] = "Select a backup file first.",
        ["bk_pass_required"] = "This backup is password-protected. Enter its passphrase.",
        ["links_hint"] = "Paste links here (one per line or any text), or drop a .txt file (or an .idmlinks file) onto this window:",
        ["btn_parse"] = "Parse links",
        ["btn_add_queue"] = "Add to IDM queue",
        ["btn_download_now"] = "Download now",
        ["btn_save_links"] = "Save links+passwords file",
        ["btn_load_links"] = "Load links file",
        ["links_count_fmt"] = "Links found: {0}",
        ["links_sent_done"] = "Sent: {0} succeeded, {1} failed.",
        ["links_pass_enable"] = "Encrypt links file with passphrase (optional):",
        ["links_file_saved"] = "Saved:\n{0}",
        ["links_file_loaded"] = "Loaded {0} links.",
        ["pw_label"] = "Archive passwords (one per line, stored in the local vault):",
        ["btn_save_pw"] = "Save passwords to vault",
        ["pw_saved"] = "Passwords saved to the local encrypted vault.",
        ["btn_ok"] = "OK",
        ["btn_cancel"] = "Cancel",
        ["cat_assign_lbl"] = "IDM category:",
        ["cat_name_lbl"] = "Name:",
        ["cat_folder_lbl"] = "Folder:",
        ["cat_mask_lbl"] = "Extensions:",
        ["btn_assign_cat"] = "Move to category",
        ["btn_new_cat"] = "New category...",
        ["btn_prio_high"] = "High priority (queue front)",
        ["btn_remove_queue"] = "Remove from queue",
        ["cat_assigned_fmt"] = "{0} entries were moved to category \"{1}\" inside IDM.",
        ["prio_high_done"] = "{0} entries moved to the front of IDM's queue (higher priority).",
        ["cat_created_fmt"] = "Category \"{0}\" created inside IDM (ID {1}).",
        ["prio_remove_done"] = "{0} entries removed from IDM's queue.",
        ["confirm_title"] = "Confirm",
        ["help_title"] = "IDM Cleaner Guide",
        ["help_text"] =
@"IDM Cleaner Guide
====================

What does this app do?
---------------------
It reads your IDM download list, quickly scans your download folders (including category folders like Music and Video), and matches them. Then you can remove records whose files are gone, fix paths of moved files inside IDM, and organize IDM's temp folder.

Quick start (step by step)
--------------------------
1) Open the app. If 'Auto-scan on startup' is on, scanning starts by itself; otherwise click 'Start scan'.
2) Wait a few seconds for the grid to fill.
3) Look at each row's color (next section).
4) Do what you need:
   - Red row (NotFound): tick/untick it, then 'Delete from list'.
   - Blue row (Elsewhere): tick it, then 'Fix path in IDM'.
   - Yellow row (Suspicious): read the Notes column; if sure, tick it and use 'Confirm & fix'.

Categories and colors
---------------------
■ Green = Found: the file is at IDM's stored path.
■ Blue = Elsewhere: file found but moved; its IDM path can be fixed.
■ Yellow = Suspicious: a same-name or same-size file exists but it is not certain (e.g. a newer version replaced it). The Notes column shows the disk file's creation date and the record's download date to help you decide.
■ Red = NotFound: no file with that name exists in the scanned folders.

Buttons and options
-------------------
• Start scan: read IDM list + scan folders + match (usually a few seconds).
• Browse...: add a custom folder to the scan.
• Add all drives: adds every drive root to the scan; for files you moved manually to another drive. Whole-drive scans are slower.
• Auto-scan on startup: the app scans by itself when opened.
• Include all drives: every scan also walks all fixed drives.
• IDM temp manager: organize the DwnlData folder (below).
• Export CSV: save scan results to a CSV/Excel file for offline review.
• Delete from list: removes ticked records from the IDM list (real files on disk are untouched).
• Hover any control for a ToolTip explaining it.

Smart auto-run
--------------
The green 'Smart auto-run' button does all safe work itself:
1) Fixes paths of blue records (exact name+size match).
2) Deletes safe temp folders (orphan + completed leftover) — if that option is on.
3) Deletes NotFound records — only if you enabled 'Auto-delete missing' (off by default, because some grabber records' real file names differ).
Downloads can also be auto-grouped by source host into IDM categories when that option is on. Suspicious entries are never touched automatically; they need your manual confirmation.
Before any change a backup is taken and a summary is shown for confirmation.

What is IDM's temp folder (DwnlData)?
-------------------------------------
IDM stores download parts in TempPath\DwnlData while downloading:
• Orphan: its entry no longer exists → safe to delete.
• Completed leftover: download finished but parts remained → safe to delete.
• Incomplete: resume data → kept; to remove it use 'Delete folder + IDM entry' (exactly like deleting from IDM, with an entry backup).

Backup and restore
------------------
Before every delete/fix, .reg files of the affected records are saved in the backups folder next to the app. To restore a record, double-click its .reg file. Operation reports are saved there too (e.g. deleted_ids.txt).

Backup & Restore (Backup tab)
------------------------------
'Create full backup' writes ONE .idmbak file containing everything: full IDM registry export, IDM data files, a sorted manifest (file name + path + download link + referer + size + date), grouped links.txt, and the passwords vault. The backup passphrase is OPTIONAL: leave it off for a plain backup, or enable it to encrypt passwords inside the file (AES-GCM) so the backup stays portable to other machines. 'Restore' imports that single file back into IDM (it first takes its own safety backup of the current state, then closes IDM, imports, and relaunches). The Links tab can also save/import a separate links+passwords file (.idmlinks) and send links to IDM's queue; archive passwords are kept in a local DPAPI-encrypted vault. On restore, paths saved in the backup are remapped onto your CURRENT IDM folders by default (main, categories, temp — and every entry's stored path), so entries point at this machine's real folders; the 'Use current IDM folders' checkbox turns that off.

Safety notes
------------
• During delete/fix, IDM must be closed; the app closes it (IDM usually hides in the tray, so it may ask you to force-close) and reopens it afterwards.
• 'Delete from list' never deletes your real downloaded files; only the list record is removed.
• Review the grid before deleting missing entries and untick anything you want to keep.
• App settings (these options) are stored in settings.json next to the app.
",
    };

    private static readonly Dictionary<string, string> Fa = new()
    {
        ["form_title"] = "IDM Cleaner — پاک‌کردن رکوردهای ناموجود از لیست IDM",
        ["cat_found"] = "موجود",
        ["cat_moved"] = "در مسیر دیگر",
        ["cat_notfound"] = "ناموجود",
        ["cat_suspicious"] = "مشکوک",
        ["status_folders_notfound"] = "پوشه‌های IDM خوانده نشد؛ مسیر را دستی وارد کنید (با ؛ جدا کنید).",
        ["status_folders_read"] = "پوشه‌های IDM خوانده شد ({0} پوشه: اصلی + دسته‌ها مثل موزیک/ویدیو/عکس/برنامه): {1}",
        ["lbl_root"] = "پوشه‌های IDM (اصلی + دسته‌ها):",
        ["btn_browse"] = "انتخاب پوشه...",
        ["btn_alldrives"] = "افزودن همه درایوها",
        ["btn_scan"] = "شروع بررسی",
        ["btn_auto"] = "اجرای خودکار هوشمند",
        ["btn_help"] = "راهنما (F1)",
        ["btn_temp"] = "مدیریت پوشه موقت IDM",
        ["lbl_filter"] = "نمایش:",
        ["filter_all"] = "همه",
        ["filter_notfound"] = "فقط ناموجود",
        ["filter_found"] = "فقط موجود",
        ["filter_moved"] = "فقط جابه‌جا شده‌ها",
        ["filter_suspicious"] = "فقط مشکوک",
        ["opt_autoscan"] = "اسکن خودکار هنگام باز شدن",
        ["opt_alldrives"] = "شامل همه درایوها در اسکن",
        ["opt_autofix"] = "اصلاح خودکار مسیرهای مطمئن",
        ["opt_autotemp"] = "پاک‌سازی خودکار پوشه موقت امن",
        ["opt_autodelete"] = "حذف خودکار ناموجودها",
        ["opt_autogroup"] = "گروه‌بندی خودکار بر اساس منبع (دسته‌های IDM)",
        ["opt_autogroup_tip"] = "در اجرای خودکار: دانلودهای هم‌سایت در یک دسته IDM گروه‌بندی می‌شوند (در صورت نیاز دسته ساخته می‌شود) — مثل پکیج‌های JDownloader، و داخل IDM دیده می‌شوند.",
        ["auto_group_line"] = "گروه‌بندی خودکار بر اساس منبع: {0} گروه، {1} رکورد در دسته‌های IDM قرار گرفت",
        ["opt_autoscan_tip"] = "با باز شدن برنامه، اسکن به‌صورت خودکار شروع می‌شود.",
        ["opt_alldrives_tip"] = "در هر اسکن، همه درایوهای ثابت هم گردانده می‌شوند (کامل‌تر، کندتر).",
        ["opt_autofix_tip"] = "در اجرای خودکار: مسیر رکوردهای آبی (یافت‌شده با اسم و حجم دقیق) داخل IDM اصلاح می‌شود.",
        ["opt_autotemp_tip"] = "در اجرای خودکار: پوشه‌های موقت یتیم و باقی‌مانده تکمیل‌شده پاک می‌شوند. پوشه‌های ناتمام هرگز خودکار پاک نمی‌شوند.",
        ["opt_autodelete_tip"] = "در اجرای خودکار: رکوردهای ناموجود هم از لیست IDM حذف می‌شوند. پیش‌فرض خاموش است؛ فقط وقتی روشن کنید که جدول را مرور کرده باشید. همیشه قبل از حذف بکاپ گرفته می‌شود.",
        ["tip_root"] = "پوشه‌های دانلود استخراج‌شده از خود IDM (اصلی + دسته‌ها: موزیک، ویدیو، عکس، برنامه...). با «؛» جدا کنید و می‌توانید پوشه دلخواه اضافه کنید.",
        ["tip_browse"] = "افزودن یک پوشه دلخواه به اسکن.",
        ["tip_alldrives"] = "ریشه همه درایوهای ثابت را به اسکن اضافه می‌کند؛ برای فایل‌هایی که دستی به درایو دیگری منتقل کرده‌اید.",
        ["tip_temp"] = "سازماندهی پوشه موقت IDM (DwnlData): حذف پوشه‌های یتیم و باقی‌مانده، نمایش پوشه‌های ناتمام.",
        ["tip_scan"] = "خواندن لیست IDM + اسکن پوشه‌ها + تطبیق فایل‌ها با لیست (معمولاً چند ثانیه).",
        ["tip_auto"] = "همه کارهای امن را یکجا انجام می‌دهد: اصلاح مسیرهای مطمئن + پاک‌سازی پوشه موقت امن (+ حذف ناموجودها فقط اگر گزینه‌اش روشن باشد). قبل از اجرا خلاصه کار را نشان می‌دهد و تأیید می‌گیرید. مشکوک‌ها هیچ‌وقت خودکار دست نمی‌خورند.",
        ["tip_help"] = "باز کردن راهنمای برنامه (کلید F1 هم همین کار را می‌کند).",
        ["tip_filter"] = "نمایش فقط یک دسته از نتایج جدول.",
        ["tip_grid"] = "سبز = موجود سر جایش | آبی = در مسیر دیگر (قابل اصلاح) | زرد = مشکوک (نیاز به بررسی) | قرمز = ناموجود. تیک هر ردیف یعنی انتخاب برای عملیات پایین صفحه.",
        ["col_select"] = "انتخاب",
        ["col_id"] = "شناسه",
        ["col_filename"] = "نام فایل",
        ["col_category"] = "وضعیت",
        ["col_path"] = "مسیر یافت‌شده",
        ["col_size"] = "حجم MB",
        ["col_date"] = "تاریخ دانلود",
        ["col_reason"] = "توضیح",
        ["counts_initial"] = "هنوز بررسی انجام نشده است.",
        ["counts_format"] = "کل: {0} | موجود: {1} | جابه‌جا شده: {2} | ناموجود: {3} | مشکوک: {4} | انتخاب‌شده: {5}",
        ["chk_relaunch"] = "بعد از حذف، IDM دوباره باز شود",
        ["btn_csv"] = "خروجی CSV",
        ["btn_fixpath"] = "اصلاح مسیر در IDM",
        ["btn_confirm"] = "تأیید مشکوک و اصلاح",
        ["btn_delete"] = "حذف از لیست",
        ["tip_relaunch"] = "بعد از حذف/اصلاح، IDM دوباره باز شود.",
        ["tip_csv"] = "ذخیره نتیجه بررسی در فایل CSV برای مشاهده در اکسل.",
        ["tip_fix"] = "برای رکوردهای آبی تیک‌خورده: مسیر ذخیره‌شده داخل IDM با مسیر واقعی فایل جایگزین می‌شود (با بکاپ .reg).",
        ["tip_confirm"] = "برای رکوردهای زرد تیک‌خورده که خودتان راستی‌آزمایی کرده‌اید: مسیر و حجم رکورد با فایل روی دیسک یکی می‌شود (با بکاپ).",
        ["tip_delete"] = "رکوردهای تیک‌خورده را از لیست IDM پاک می‌کند (با بکاپ .reg). فایل‌های واقعی روی دیسک پاک نمی‌شوند. رکوردهای آبی با این دکمه حذف نمی‌شوند.",
        ["close"] = "بستن",
        ["error"] = "خطا",
        ["done"] = "تمام شد",
        ["status_drives_already"] = "همه درایوها از قبل در لیست اسکن هستند.",
        ["status_drives_added"] = "درایوهای اضافه‌شده به اسکن: {0} — اسکن کل درایوها ممکن است چند دقیقه طول بکشد.",
        ["lang_label"] = "زبان:",
        ["lang_restart"] = "زبان تغییر کرد. برای اعمال، برنامه دوباره اجرا شود؟",
        ["lang_restart_title"] = "زبان",
        ["auto_initial_scan"] = "اسکن اولیه برای اجرای خودکار...",
        ["auto_need_scan"] = "اول اسکن را اجرا کنید تا داده‌ای برای خودکارسازی باشد.",
        ["auto_temp_scanning"] = "در حال بررسی پوشه موقت IDM برای برنامه خودکار...",
        ["auto_nothing"] = "موردی برای انجام خودکار پیدا نشد.\nرکوردهای مشکوک هیچ‌وقت خودکار دست نمی‌خورند؛ از جدول بررسی و با «تأیید مشکوک و اصلاح» دستی درست کنید.",
        ["auto_summary"] = "اصلاح مسیر: {0} رکورد\nحذف از لیست: {1} رکورد ناموجود{2}\nپاک‌سازی پوشه موقت: {3} پوشه ({4}MB آزاد می‌شود)\n\nقبل از هر تغییر بکاپ گرفته می‌شود و IDM بسته (و بعد دوباره باز) می‌شود.\nاجرای خودکار انجام شود؟",
        ["auto_del_disabled"] = " (غیرفعال)",
        ["auto_title"] = "اجرای خودکار هوشمند",
        ["status_backing_up"] = "در حال گرفتن بکاپ از رکوردهای انتخاب‌شده...",
        ["backup_failed"] = "بکاپ گرفته نشد؛ هیچ تغییری انجام نمی‌شود:\n{0}",
        ["auto_fix_reason"] = "مسیر در حالت خودکار اصلاح شد",
        ["auto_done_status"] = "اجرای خودکار تمام شد. گزارش: {0}",
        ["auto_done_body"] = "تمام شد:\n• مسیر اصلاح‌شده: {0}\n• حذف از لیست: {1}\n• پوشه موقت پاک‌شده: {2} ({3}MB)\n\nبکاپ و گزارش:\n{4}",
        ["auto_done_title"] = "اجرای خودکار تمام شد",
        ["scan_invalid_folder"] = "پوشه دانلود معتبر نیست:\n{0}",
        ["status_reading"] = "خواندن لیست دانلودهای تمام‌شده از IDM...",
        ["status_completed_count"] = "تعداد دانلود تمام‌شده در لیست IDM: {0} — در حال اسکن پوشه‌ها...",
        ["status_indexing"] = "در حال ایندکس‌کردن فایل‌ها... {0} فایل",
        ["status_everything"] = "از ایندکس آماده Everything استفاده شد ({0} فایل) — در حال تطبیق...",
        ["status_parallel"] = "اسکن موازی تمام شد ({0} فایل ایندکس شد) — در حال تطبیق...",
        ["status_done_everything"] = "بررسی تمام شد (ایندکس Everything).",
        ["status_done"] = "بررسی تمام شد.",
        ["status_error_occurred"] = "خطا رخ داد.",
        ["export_first"] = "اول بررسی را اجرا کنید.",
        ["export_saved"] = "خروجی ذخیره شد:\n{0}",
        ["closeidm_status"] = "در حال بستن IDM...",
        ["closeidm_question"] = "IDM بسته نشد. آن را با زور ببندم؟\n(دانلودهای در حال انجام متوقف می‌شوند)",
        ["closeidm_title"] = "IDM هنوز باز است",
        ["closeidm_aborted"] = "عملیات لغو شد. هیچ چیزی تغییر نکرد.\nبکاپ در این مسیر ذخیره شده:\n{0}",
        ["fix_none"] = "رکورد «جابه‌جا شده» انتخاب نشده است.\nاول تیک رکوردهای آبی (در مسیر دیگر) را بزنید.",
        ["fix_confirm"] = "{0} رکورد پیدا شده در مسیر دیگری هستند.\n\nمسیر ذخیره‌شده داخل IDM برای آن‌ها با مسیر واقعی فایل جایگزین می‌شود.\nاول بکاپ گرفته می‌شود در:\n{1}\n\nبرای اصلاح، IDM باید بسته باشد؛ برنامه آن را می‌بندد.\nادامه می‌دهید؟",
        ["fix_confirm_title"] = "تأیید اصلاح مسیر در IDM",
        ["fix_reason_done"] = "مسیر داخل IDM اصلاح شد",
        ["fix_error"] = "خطا هنگام اصلاح:\n{0}\n\nبکاپ سالم است:\n{1}",
        ["fix_done_status"] = "تمام شد: مسیر {0} فایل داخل IDM اصلاح شد.",
        ["fix_done_body"] = "{0} مسیر داخل IDM اصلاح شد.\n\nبکاپ (.reg) در:\n{1}",
        ["confirm_none"] = "رکورد «مشکوک» انتخاب نشده است.\nتیک رکوردهای زرد را بعد از بررسی ستون «توضیح» (حجم و تاریخ ساخت فایل) بزنید.",
        ["confirm_body"] = "{0} رکورد مشکوک با تأیید شما اصلاح می‌شود:\nمسیر ذخیره‌شده و حجم رکورد در IDM با فایل پیداشده روی دیسک یکی می‌شود.\n\nاول بکاپ گرفته می‌شود در:\n{1}\n\nبرای اصلاح، IDM باید بسته باشد؛ برنامه آن را می‌بندد.\nادامه می‌دهید؟",
        ["confirm_title"] = "تأیید دستی مشکوک‌ها",
        ["confirm_reason_done"] = "با تأیید دستی، مسیر و حجم رکورد اصلاح شد",
        ["confirm_done_status"] = "تمام شد: {0} رکورد مشکوک با تأیید دستی اصلاح شد.",
        ["confirm_done_body"] = "{0} رکورد مشکوک اصلاح شد.\n\nبکاپ (.reg) در:\n{1}",
        ["delete_none"] = "هیچ رکورد قابل‌حذفی انتخاب نشده است.\n(رکوردهای آبی «در مسیر دیگر» با دکمه اصلاح مسیر درست می‌شوند، نه حذف.)",
        ["delete_confirm"] = "{0} رکورد از لیست IDM پاک می‌شود.\n\nاول از آن‌ها بکاپ گرفته می‌شود در:\n{1}\n\nبرای حذف، IDM باید بسته باشد؛ برنامه آن را می‌بندد.\nفایل‌های روی دیسک دست نخورده‌اند.\n\nادامه می‌دهید؟",
        ["delete_confirm_title"] = "تأیید پاک‌کردن از لیست IDM",
        ["delete_error"] = "خطا هنگام حذف:\n{0}\n\nبکاپ سالم است:\n{1}",
        ["delete_done_status"] = "تمام شد: {0} رکورد از لیست IDM پاک شد.",
        ["delete_done_body"] = "{0} رکورد از لیست IDM پاک شد.\n\nبکاپ (.reg) در:\n{1}\n\nبرای برگرداندن، آن فایل‌ها را دوبار کلیک کنید (Registry Editor).",
        ["temp_title"] = "مدیریت پوشه موقت IDM (DwnlData)",
        ["temp_scanning"] = "در حال اسکن پوشه موقت IDM...",
        ["temp_path_status"] = "پوشه موقت: {0}",
        ["temp_scan_error"] = "خطا در اسکن: {0}",
        ["temp_counts"] = "یتیم: {0} پوشه ({1}GB) | باقی‌مانده تکمیل‌شده: {2} ({3}GB) | ناتمام (نگه‌داشته می‌شود): {4} ({5}GB) | قابل پاک‌کردن امن: {6}GB",
        ["temp_cat_orphan"] = "یتیم (بدون رکورد)",
        ["temp_cat_completed"] = "باقی‌مانده تکمیل‌شده",
        ["temp_cat_incomplete"] = "ناتمام (داده ادامه دانلود)",
        ["col_temp_folder"] = "نام پوشه موقت",
        ["col_temp_category"] = "دسته",
        ["col_temp_entryid"] = "شناسه رکورد IDM",
        ["col_temp_files"] = "تعداد فایل",
        ["col_temp_lastwrite"] = "آخرین تغییر",
        ["temp_relaunch"] = "بعد از عملیات IDM دوباره باز شود",
        ["temp_btn_delete_folders"] = "پاک‌کردن پوشه‌های انتخاب‌شده",
        ["temp_btn_delete_entry"] = "حذف پوشه + رکورد IDM",
        ["temp_aborted"] = "عملیات لغو شد. هیچ چیزی پاک نشد.",
        ["temp_none_safe"] = "پوشه امنِ انتخاب‌شده‌ای نیست.\nپوشه‌های ناتمام داده ادامه دانلود هستن و با این دکمه پاک نمی‌شن.",
        ["temp_delete_confirm"] = "{0} پوشه موقت ({1}MB) پاک می‌شود.{2}\n\nادامه می‌دهید؟",
        ["temp_skipped_note"] = "\n{0} پوشه ناتمام انتخاب‌شده عمداً رد شد.",
        ["temp_delete_confirm_title"] = "تأیید پاک‌کردن پوشه‌های موقت",
        ["temp_deleted_errors"] = "{0} پوشه پاک شد.\nخطا در:\n{1}",
        ["temp_deleted_done"] = "{0} پوشه پاک شد و فضا آزاد شد.",
        ["temp_none_incomplete"] = "پوشه ناتمامِ انتخاب‌شده‌ای نیست.\nتیک پوشه‌های سبز (ناتمام) را بزنید.",
        ["temp_delete_entry_confirm"] = "{0} پوشه ناتمام ({1}MB) همراه با رکوردشان از لیست IDM پاک می‌شود.\nیعنی ادامه دانلود آن‌ها دیگر ممکن نخواهد بود (دقیقاً مثل حذف از خود IDM).\n\nاول از رکوردها بکاپ گرفته می‌شود در:\n{2}\n\nادامه می‌دهید؟",
        ["temp_delete_entry_title"] = "حذف پوشه و رکورد IDM",
        ["temp_backup_failed"] = "بکاپ گرفته نشد؛ حذفی انجام نمی‌شود:\n{0}",
        ["temp_entry_done"] = "{0} پوشه و {1} رکورد از لیست IDM پاک شد.\n\nبکاپ رکوردها:\n{2}{3}",
        ["temp_errors_part"] = "\n\nخطاها:\n{0}",
        ["reason_stored_ok"] = "در مسیر ذخیره‌شده IDM موجود است",
        ["reason_stored_size_mismatch"] = "در مسیر ذخیره‌شده IDM هست ولی حجمش با رکورد نمی‌خواند",
        ["reason_notfound"] = "در پوشه‌های اسکن‌شده یافت نشد",
        ["reason_moved"] = "فایل در مسیر دیگری پیدا شد؛ مسیر داخل IDM قابل اصلاح است",
        ["reason_diff_name"] = "فایل هم‌حجم با اسم متفاوت پیدا شد؛ برای اصلاح مسیر مطمئن نیست",
        ["reason_size_mismatch"] = "فایل هم‌نام هست ولی حجمش با رکورد IDM نمی‌خواند",
        ["reason_moved_nameonly"] = "با نام در مسیر دیگری پیدا شد (حجم رکورد نامشخص)؛ مسیر داخل IDM قابل اصلاح است",
        ["reason_found_size"] = "یافت شد (حجم دقیق هم‌خوان است)",
        ["reason_found_size_many"] = "یافت شد (حجم دقیق هم‌خوان است؛ {0} فایل هم‌نام)",
        ["reason_found_nameonly"] = "یافت شد (حجم رکورد نامشخص است؛ تطبیق با نام)",
        ["no_selection"] = "چیزی انتخاب نشده است. اول ردیف‌ها را تیک بزنید.",
        ["tip_backup_btn"] = "بکاپ کامل و ریستور (.idmbak)، فایل جدا‌ی لینک‌ها و پسوردها، گاوصندوق محلی پسورد و فرستادن لینک به IDM.",
        ["tip_category_combo"] = "دسته‌های IDM (از خود IDM). رکوردهای تیک‌خورده به دسته انتخاب‌شده منتقل می‌شوند و داخل IDM زیر همان دسته دیده می‌شوند.",
        ["tip_assign_cat"] = "انتقال رکوردهای تیک‌خورده به دسته انتخاب‌شده در IDM (با بکاپ؛ IDM حین انتقال بسته است).",
        ["tip_new_cat"] = "ساخت یک دسته جدید داخل IDM (نام + پوشه + پسوندها).",
        ["tip_prio_high"] = "انتقال رکوردهای تیک‌خورده به ابتدای صف IDM تا هنگام اجرای صف، اول دانلود شوند. اولویت فقط در حالت صف اثر دارد.",
        ["tip_remove_queue"] = "حذف رکوردهای تیک‌خورده از صف IDM.",
        ["cat_confirm_fmt"] = "{0} رکورد به دسته «{1}» در IDM منتقل شوند؟\nاول بکاپ گرفته می‌شود و IDM حین انتقال بسته می‌شود.",
        ["btn_backup_links"] = "بکاپ / ریستور / لینک‌ها",
        ["tab_backup"] = "بکاپ و ریستور",
        ["tab_links"] = "لینک‌ها و پسوردها",
        ["bk_pass_enable"] = "پسورد بکاپ (اختیاری)",
        ["bk_include_temp"] = "شامل تکه‌های موقت (DwnlData) — ممکن است چند گیگ باشد",
        ["bk_include_data"] = "شامل فایل‌های دیتای IDM",
        ["bk_create_btn"] = "ساخت بکاپ کامل (.idmbak)",
        ["bk_done_backup"] = "بکاپ ساخته شد:\n{0}\nرکوردها: {1} | پسوردها رمزنگاری‌شده: {2}",
        ["bk_select_backup"] = "انتخاب فایل بکاپ (.idmbak)",
        ["bk_inspect_fmt"] = "ساخته‌شده: {0}\nرکوردها: {1} | پسوردها رمزنگاری‌شده: {2} | تکه موقت شامل: {3}",
        ["bk_restore_btn"] = "ریستور این بکاپ در IDM",
        ["bk_wrong_pass"] = "پسورد اشتباه است یا فایل بکاپ خراب است. هیچ تغییری انجام نشد.",
        ["bk_restore_done"] = "ریستور تمام شد:\n• رکوردها: {0}\n• فایل‌های دیتا برگردانده شد: {1}\n• پسورد آرشیو وارد شد: {2}\n• مسیرهای نگاشت‌شده به پوشه‌های فعلی IDM: {4}\n\nبکاپ ایمنی وضعیت قبلی:\n{3}",
        ["bk_remap_current"] = "استفاده از مسیرهای فعلی IDM (نگاشت مسیرهای بکاپ)",
        ["bk_remap_tip"] = "وقتی روشن است (پیش‌فرض)، مسیرهای اصلی/دسته/موقت داخل بکاپ روی پوشه‌های فعلی IDM همین سیستم نگاشت می‌شوند و مسیر ذخیره‌شده هر رکورد هم اصلاح می‌شود. خاموش یعنی مسیرهای بکاپ عیناً برگردانده شوند.",
        ["bk_prebackup_failed"] = "بکاپ ایمنی از وضعیت فعلی گرفته نشد؛ ریستور لغو شد:\n{0}",
        ["bk_need_file"] = "اول یک فایل بکاپ انتخاب کنید.",
        ["bk_pass_required"] = "این بکاپ پسورد دارد. پسورد بکاپ را وارد کنید.",
        ["links_hint"] = "لینک‌ها را اینجا پیست کنید (هرکدام یک خط یا هر متنی)، یا یک فایل متنی (یا فایل لینک .idmlinks) را روی این پنجره رها کنید:",
        ["btn_parse"] = "شناسایی لینک‌ها",
        ["btn_add_queue"] = "افزودن به صف IDM",
        ["btn_download_now"] = "دانلود فوری",
        ["btn_save_links"] = "ذخیره فایل لینک‌ها و پسوردها",
        ["btn_load_links"] = "وارد کردن فایل لینک‌ها",
        ["links_count_fmt"] = "لینک یافت‌شده: {0}",
        ["links_sent_done"] = "ارسال شد: {0} موفق، {1} ناموفق.",
        ["links_pass_enable"] = "رمزنگاری فایل لینک‌ها با پسورد (اختیاری):",
        ["links_file_saved"] = "ذخیره شد:\n{0}",
        ["links_file_loaded"] = "{0} لینک وارد شد.",
        ["pw_label"] = "پسوردهای آرشیو (هرکدام یک خط، در گاوصندوق محلی ذخیره می‌شود):",
        ["btn_save_pw"] = "ذخیره پسوردها در گاوصندوق",
        ["pw_saved"] = "پسوردها در گاوصندوق رمزنگاری‌شده محلی ذخیره شدند.",
        ["btn_ok"] = "تأیید",
        ["btn_cancel"] = "لغو",
        ["cat_assign_lbl"] = "دسته IDM:",
        ["cat_name_lbl"] = "نام:",
        ["cat_folder_lbl"] = "پوشه:",
        ["cat_mask_lbl"] = "پسوندها:",
        ["btn_assign_cat"] = "انتقال به دسته",
        ["btn_new_cat"] = "دسته جدید...",
        ["btn_prio_high"] = "اولویت بالا (جلوی صف)",
        ["btn_remove_queue"] = "حذف از صف",
        ["cat_assigned_fmt"] = "{0} رکورد داخل IDM به دسته «{1}» منتقل شدند.",
        ["prio_high_done"] = "{0} رکورد به جلوی صف IDM منتقل شدند (اولویت بالاتر).",
        ["cat_created_fmt"] = "دسته «{0}» داخل IDM ساخته شد (شناسه {1}).",
        ["prio_remove_done"] = "{0} رکورد از صف IDM حذف شدند.",
        ["confirm_title"] = "تأیید",
        ["help_title"] = "راهنمای IDM Cleaner",
        ["help_text"] =
@"راهنمای IDM Cleaner
====================

این برنامه چه می‌کند؟
---------------------
لیست دانلودهای IDM را می‌خواند، پوشه‌های دانلود شما (از جمله پوشه‌های دسته‌ها مثل موزیک و ویدیو) را سریع اسکن می‌کند و با هم تطبیق می‌دهد. بعد می‌توانید رکوردهایی را که فایلشان دیگر نیست از لیست IDM پاک کنید، مسیر رکوردهایی را که فایلشان جابه‌جا شده اصلاح کنید، و پوشه موقت IDM را سازماندهی کنید.

شروع سریع (قدم‌به‌قدم)
---------------------
۱) برنامه را باز کنید. اگر گزینه «اسکن خودکار» روشن باشد خودش اسکن را شروع می‌کند؛ وگرنه دکمه «شروع بررسی» را بزنید.
۲) چند ثانیه صبر کنید تا جدول پر شود.
۳) رنگ هر رکورد را ببینید (بخش بعدی).
۴) کار موردنظرتان را انجام دهید:
   - رکورد قرمز (ناموجود): تیکش بزنید/بردارید، بعد «حذف از لیست».
   - رکورد آبی (در مسیر دیگر): تیک بزنید، بعد «اصلاح مسیر در IDM».
   - رکورد زرد (مشکوک): ستون «توضیح» را بخوانید؛ اگر مطمئنید تیک بزنید و «تأیید مشکوک و اصلاح».

معنی دسته‌ها و رنگ‌ها
-------------------
■ سبز = موجود: فایل سر جای ذخیره‌شده خودش در IDM هست.
■ آبی = در مسیر دیگر: فایل پیدا شده ولی جابه‌جا شده؛ مسیرش داخل IDM قابل اصلاح است.
■ زرد = مشکوک: فایل هم‌نام یا هم‌حجم هست ولی کاملاً مطمئن نیست (مثلاً نسخه جدیدتر جایگزین شده). نیاز به بررسی شما دارد؛ در ستون توضیح تاریخ ساخت فایل روی دیسک و تاریخ دانلود رکورد نوشته شده تا راحت‌تر تصمیم بگیرید.
■ قرمز = ناموجود: هیچ فایلی با آن اسم در پوشه‌های اسکن‌شده نیست.

دکمه‌ها و گزینه‌ها
-----------------
• شروع بررسی: خواندن لیست IDM + اسکن پوشه‌ها + تطبیق (معمولاً چند ثانیه).
• انتخاب پوشه...: افزودن یک پوشه دلخواه به اسکن.
• افزودن همه درایوها: ریشه همه درایوها به اسکن اضافه می‌شود؛ برای فایل‌هایی که دستی به درایو دیگری منتقل کرده‌اید. اسکن کل درایوها کندتر است.
• اسکن خودکار هنگام باز شدن: برنامه که باز شود خودش اسکن می‌کند.
• شامل همه درایوها: در هر اسکن، همه درایوهای ثابت هم گَردانده می‌شوند.
• مدیریت پوشه موقت IDM: سازماندهی پوشه DwnlData (توضیح پایین).
• خروجی CSV: ذخیره نتیجه بررسی در فایل اکسل/CSV برای بررسی آفلاین.
• حذف از لیست: رکوردهای تیک‌خورده را از لیست IDM پاک می‌کند (فایل‌های روی دیسک دست نمی‌خورند).
• با راهنمای موس (ToolTip) روی هر دکمه بروید تا توضیحش را ببینید.

اجرای خودکار هوشمند
-------------------
دکمه سبز «اجرای خودکار هوشمند» همه کارهای امن را خودش انجام می‌دهد:
۱) اصلاح مسیر رکوردهای آبی (فایل با اسم و حجم دقیق پیدا شده).
۲) پاک‌کردن پوشه‌های موقت امن (یتیم و باقی‌مانده تکمیل‌شده) — اگر گزینه‌اش روشن باشد.
۳) حذف رکوردهای ناموجود — فقط اگر شما گزینه «حذف خودکار ناموجودها» را فعال کرده باشید (پیش‌فرض خاموش است، چون بعضی رکوردهای Grabber اسم واقعی فایلشان فرق دارد).
دانلودها همچنین می‌توانند با فعال بودن گزینه مربوطه، بر اساس سایت مبدأ به‌صورت خودکار در دسته‌های IDM گروه‌بندی شوند. مورد مشکوک هیچ‌وقت خودکار دست نمی‌خورد؛ فقط با تأیید دستی شما اصلاح می‌شود.
قبل از هر تغییر، از رکوردهای درگیر بکاپ گرفته می‌شود و خلاصه کار در dialogs نشان داده می‌شود.

پوشه موقت IDM (DwnlData) چیست؟
------------------------------
IDM تکه‌های دانلود را موقع دانلود در TempPath\DwnlData نگه می‌دارد:
• یتیم: رکوردش در IDM نیست → پاک‌کردنش امن است.
• باقی‌مانده تکمیل‌شده: دانلود تمام شده ولی تکه‌ها مانده‌اند → پاک‌کردنش امن است.
• ناتمام: داده ادامه دانلود است → نگه داشته می‌شود؛ برای حذفش از «حذف پوشه + رکورد IDM» استفاده کنید (دقیقاً مثل حذف از خود IDM و همراه با بکاپ رکورد).

بکاپ و برگرداندن
---------------
قبل از هر حذف/اصلاح، فایل‌های .reg رکوردها در پوشه backups کنار برنامه ذخیره می‌شوند. برای برگرداندن یک رکورد کافی است روی فایل .reg آن دوبار کلیک کنید. گزارش کارها هم در همان پوشه (مثلاً deleted_ids.txt) ذخیره می‌شود.

بکاپ و ریستور (تب بکاپ و ریستور)
------------------------------
دکمه «ساخت بکاپ کامل» همه‌چیز را در **یک فایل** .idmbak می‌نویسد: Export کامل رجیستری IDM، فایل‌های دیتای IDM، مانیفست مرتب‌شده (اسم فایل + مسیر + لینک دانلود + صفحه مبدأ + حجم + تاریخ)، فایل لینک‌های گروه‌بندی‌شده و گاوصندوق پسوردها. پسورد بکاپ **اختیاری** است: خاموش یعنی بکاپ ساده، روشن یعنی پسوردها داخل فایل با AES رمز می‌شوند تا روی سیستم‌های دیگر هم قابل ریستور باشند. «ریستور» همان یک فایل را برمی‌گرداند (اول خودش از وضعیت فعلی بکاپ ایمنی می‌گیرد، IDM را می‌بندد، ایمپورت می‌کند و دوباره باز می‌کند). در تب لینک‌ها همچنین می‌توانید فایل جدا‌ی لینک‌ها و پسوردها (.idmlinks) ذخیره/وارد کنید و لینک‌ها را به صف IDM بفرستید؛ پسوردهای آرشیو در گاوصندوق محلی (DPAPI) نگه داشته می‌شوند. هنگام ریستور، مسیرهای ذخیره‌شده در بکاپ به‌صورت پیش‌فرض روی پوشه‌های فعلی IDM همین سیستم نگاشت می‌شوند (اصلی، دسته‌ها، موقت و مسیر ذخیره‌شده هر رکورد)؛ با برداشتن تیک «استفاده از مسیرهای فعلی IDM» می‌توانید برگرداندن عین مسیرهای بکاپ را انتخاب کنید.

نکات ایمنی مهم
-------------
• هنگام حذف یا اصلاح، IDM باید بسته باشد؛ برنامه خودش آن را می‌بندد (چون IDM به Tray می‌رود، ممکن است از شما اجازه بستن اجباری بپرسد) و در پایان دوباره بازش می‌کند.
• فایل‌های روی دیسک شما (دانلودهای واقعی) با دکمه «حذف از لیست» پاک نمی‌شوند؛ فقط رکورد لیست پاک می‌شود.
• قبل از حذف ناموجودها، جدول را مرور کنید و تیک آن‌هایی را که نگه می‌دارید بردارید.
• تنظیمات برنامه (این گزینه‌ها) در فایل settings.json کنار برنامه ذخیره می‌شوند.
",
    };
}
