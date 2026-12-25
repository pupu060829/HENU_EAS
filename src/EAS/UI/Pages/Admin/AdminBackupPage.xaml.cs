using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;
using Microsoft.Win32;

namespace EAS.UI.Pages.Admin
{
    /// <summary>
    /// 数据备份与恢复（管理员）
    ///  - 对应 SRS 4.2(6)：支持数据库手动备份和数据恢复
    ///  - 备份优先用 mysqldump，缺失时自动回退内置导出
    ///  - 恢复前自动做安全备份，恢复后提示重启程序
    /// </summary>
    public partial class AdminBackupPage : UserControl
    {
        private readonly List<Button> _buttons = new List<Button>();
        private bool _busy;

        public AdminBackupPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _buttons.Add(UiHelper.AddButton(ToolbarPanel, "立即备份", OnBackup));
                _buttons.Add(UiHelper.AddButton(ToolbarPanel, "恢复选中项", OnRestoreSelected));
                _buttons.Add(UiHelper.AddButton(ToolbarPanel, "从文件恢复", OnRestoreFromFile));
                _buttons.Add(UiHelper.AddButton(ToolbarPanel, "删除", OnDelete));
                _buttons.Add(UiHelper.AddButton(ToolbarPanel, "打开目录", OnOpenDir));
                _buttons.Add(UiHelper.AddButton(ToolbarPanel, "刷新", Refresh));

                MainListView.MouseDoubleClick += (a, b) => OnRestoreSelected();
                Refresh();
            };
        }

        // ================= 列表 / 状态 =================
        private void Refresh()
        {
            try
            {
                DirBox.Text = DbBackupService.BackupDir;

                string dump = DbBackupService.FindMysqldump();
                if (dump != null)
                    EngineText.Text = "备份引擎：mysqldump";
                else
                    EngineText.Text = "备份引擎：内置导出（未找到 mysqldump）";

                var files = DbBackupService.ListBackups();
                MainListView.ItemsSource = files;
                StatusText.Text = files.Count == 0
                    ? "暂无备份文件，点击“立即备份”生成第一个备份"
                    : "共 " + files.Count + " 个备份文件 · 库名 " + DbBackupService.DatabaseName;
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void SetBusy(bool busy, string text)
        {
            _busy = busy;
            Bar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            foreach (var b in _buttons) b.IsEnabled = !busy;
            ChangeDirBtn.IsEnabled = !busy;
            if (!string.IsNullOrEmpty(text)) StatusText.Text = text;
        }

        // ================= 备份 =================
        private async void OnBackup()
        {
            if (_busy) return;

            string file = Path.Combine(DbBackupService.BackupDir, DbBackupService.SuggestFileName());
            if (File.Exists(file))
            {
                // 同一秒内重复点击时加毫秒后缀，避免覆盖
                file = Path.Combine(DbBackupService.BackupDir,
                    "edu_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".sql");
            }

            SetBusy(true, "正在备份…");
            try
            {
                string engineBefore = DbBackupService.HasMysqldump ? "mysqldump" : "内置导出";

                string result = await System.Threading.Tasks.Task.Run(() =>
                    DbBackupService.Backup(file, msg =>
                        Dispatcher.Invoke(() => StatusText.Text = msg)));

                var fi = new FileInfo(result);
                long size = fi.Exists ? fi.Length : 0;

                SystemService.Log("数据库备份", DbBackupService.DatabaseName,
                    "生成备份文件 " + Path.GetFileName(result) + "（" + engineBefore + "，" + SizeText(size) + "）");

                Refresh();
                UiHelper.Info("备份完成。\n\n文件：" + result + "\n大小：" + SizeText(size) + "\n引擎：" + engineBefore,
                    "备份成功");
            }
            catch (Exception ex)
            {
                await System.Threading.Tasks.Task.Run(() =>
                    SystemService.Log("数据库备份", DbBackupService.DatabaseName, "备份失败：" + ex.Message));
                UiHelper.Error("备份失败：" + ex.Message);
                StatusText.Text = "备份失败：" + ex.Message;
            }
            finally
            {
                SetBusy(false, null);
            }
        }

        // ================= 恢复 =================
        private void OnRestoreSelected()
        {
            if (_busy) return;
            var item = MainListView.SelectedItem as BackupFileInfo;
            if (item == null)
            {
                UiHelper.Info("请先在列表中选择一个备份文件。");
                return;
            }
            Restore(item.FullPath);
        }

        private void OnRestoreFromFile()
        {
            if (_busy) return;
            var dlg = new OpenFileDialog
            {
                Title  = "选择要恢复的备份文件",
                Filter = "SQL 备份文件|*.sql|所有文件|*.*",
                InitialDirectory = DbBackupService.BackupDir
            };
            if (dlg.ShowDialog() == true) Restore(dlg.FileName);
        }

        private async void Restore(string path)
        {
            string name = Path.GetFileName(path);
            long size = 0;
            try { size = new FileInfo(path).Length; } catch { }

            // 二次确认（不可逆操作，按 4.3(4) 要求强提示）
            bool ok = UiHelper.Confirm(
                "即将用备份文件覆盖当前数据库，此操作【不可撤销】。\n\n" +
                "备份文件：" + name + "\n" +
                "文件大小：" + SizeText(size) + "\n" +
                "目标数据库：" + DbBackupService.DatabaseName + "\n\n" +
                "恢复前系统会自动再做一次安全备份，但当前数据仍将被覆盖。\n" +
                "是否继续？",
                "恢复数据库（高风险操作）");
            if (!ok) { StatusText.Text = "已取消恢复"; return; }

            bool ok2 = UiHelper.Confirm(
                "请再次确认：恢复过程中请勿关闭程序，也不要让其他人使用系统。\n\n" +
                "确定执行恢复？", "二次确认");
            if (!ok2) { StatusText.Text = "已取消恢复"; return; }

            SetBusy(true, "正在恢复…");
            try
            {
                string autoFile = await System.Threading.Tasks.Task.Run(() =>
                    DbBackupService.Restore(path, msg =>
                        Dispatcher.Invoke(() => StatusText.Text = msg)));

                await System.Threading.Tasks.Task.Run(() =>
                    SystemService.Log("数据库恢复", DbBackupService.DatabaseName,
                        "从 " + name + " 恢复，恢复前安全备份 " + Path.GetFileName(autoFile)));

                Refresh();
                UiHelper.Info(
                    "恢复完成。\n\n" +
                    "数据来源：" + name + "\n" +
                    "恢复前安全备份：" + Path.GetFileName(autoFile) + "\n\n" +
                    "请退出并重新启动程序，以确保界面数据与恢复后的数据库一致。",
                    "恢复成功");
            }
            catch (Exception ex)
            {
                await System.Threading.Tasks.Task.Run(() =>
                    SystemService.Log("数据库恢复", DbBackupService.DatabaseName,
                        "从 " + name + " 恢复失败：" + ex.Message));
                UiHelper.Error(
                    "恢复失败：" + ex.Message + "\n\n" +
                    "若数据库已被部分修改，可使用备份目录中的 auto_before_restore_*.sql 回退。");
                StatusText.Text = "恢复失败：" + ex.Message;
            }
            finally
            {
                SetBusy(false, null);
            }
        }

        // ================= 其它操作 =================
        private void OnDelete()
        {
            if (_busy) return;
            var item = MainListView.SelectedItem as BackupFileInfo;
            if (item == null) { UiHelper.Info("请先选择要删除的备份文件。"); return; }

            if (!UiHelper.Confirm("确定删除备份文件？\n\n" + item.FileName, "删除备份")) return;
            try
            {
                DbBackupService.DeleteBackup(item.FullPath);
                SystemService.Log("删除备份", DbBackupService.DatabaseName, "删除备份文件 " + item.FileName);
                Refresh();
                StatusText.Text = "已删除：" + item.FileName;
            }
            catch (Exception ex)
            {
                UiHelper.Error("删除失败：" + ex.Message);
            }
        }

        private void OnOpenDir()
        {
            try
            {
                string dir = DbBackupService.BackupDir;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
            }
            catch (Exception ex)
            {
                UiHelper.Error("无法打开目录：" + ex.Message);
            }
        }

        private void ChangeDir_OnClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            try
            {
                var dlg = new OpenFolderDialog
                {
                    Title = "选择备份文件存放目录",
                    InitialDirectory = DbBackupService.BackupDir
                };
                if (dlg.ShowDialog() == true)
                {
                    DbBackupService.BackupDir = dlg.FolderName;
                    Refresh();
                    StatusText.Text = "备份目录已切换到：" + dlg.FolderName;
                }
            }
            catch (Exception ex)
            {
                UiHelper.Error("切换目录失败：" + ex.Message);
            }
        }

        private static string SizeText(long size)
        {
            if (size < 1024) return size + " B";
            if (size < 1024 * 1024) return (size / 1024.0).ToString("0.0") + " KB";
            return (size / 1024.0 / 1024.0).ToString("0.00") + " MB";
        }
    }
}
