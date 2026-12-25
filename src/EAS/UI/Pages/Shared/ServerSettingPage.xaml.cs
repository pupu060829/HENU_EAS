using EAS.DAL.State;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Shared
{
    /// <summary>
    /// 数据库连接设置面板。改动任一输入项即时落盘，供下次启动使用。
    /// </summary>
    public partial class ServerSettingPage : UserControl
    {
        /// <summary>点击收起按钮时触发，由登录页负责把登录表单恢复显示。</summary>
        public event EventHandler Collapsed;

        public ServerSettingPage()
        {
            InitializeComponent();
            RestoreFromConfig();
        }

        /// <summary>把已保存的连接参数回填到输入框。</summary>
        private void RestoreFromConfig()
        {
            AppState.DatabaseInfoShowStatus = true;

            var cfg = ConnectionSettingService.Load();

            ServerIpBox.Text        = cfg.Host;
            ServerPortBox.Text      = cfg.Port;
            DbUserBox.Text          = cfg.User;
            DbPasswordBox.Password  = cfg.Password;
            DbNameBox.Text          = cfg.Database;

            AppState.DatabaseInfoShowStatus = false;
        }

        /// <summary>收起设置面板：只通知宿主页面，由宿主移除本控件并恢复登录表单。</summary>
        private void OnCollapseSetting(object sender, RoutedEventArgs e)
        {
            AppState.ServerSetPlanShow = false;
            Collapsed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// 输入项变更时保存。加载阶段由 DatabaseInfoShowStatus 拦截，避免回填过程触发写盘。
        /// </summary>
        private void PersistIfReady()
        {
            if (AppState.DatabaseInfoShowStatus) return;

            var cfg = new ConnectionSettings
            {
                Host     = ServerIpBox.Text.Trim(),
                Port     = ServerPortBox.Text.Trim(),
                User     = DbUserBox.Text.Trim(),
                Password = DbPasswordBox.Password,
                Database = DbNameBox.Text.Trim()
            };

            try
            {
                ConnectionSettingService.Save(cfg);
            }
            catch (Exception ex)
            {
                MessageBox.Show("配置保存失败：" + ex.Message, "提示");
            }
        }

        private void ServerIpBox_OnTextChanged(object sender, TextChangedEventArgs e)        => PersistIfReady();
        private void ServerPortBox_OnTextChanged(object sender, TextChangedEventArgs e)      => PersistIfReady();
        private void DbUserBox_OnTextChanged(object sender, TextChangedEventArgs e)          => PersistIfReady();
        private void OnSecretChanged(object sender, RoutedEventArgs e)       => PersistIfReady();
        private void DbNameBox_OnTextChanged(object sender, TextChangedEventArgs e)          => PersistIfReady();
    }
}
