using EAS.DAL.State;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EAS.BLL.Services;
using EAS.UI.Pages.Shared;

namespace EAS.UI
{
    public partial class Login : Window
    {
        public Login()
        {
            InitializeComponent();
            // 默认选中 "管理员"
            RoleCombo.SelectedIndex = 2;
        }

        private void OnFieldEnter(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) OnSignIn(SubmitButton, new RoutedEventArgs());
        }

        private void OnReady(object sender, RoutedEventArgs e)
        {
            try
            {
                ConnectionSettingService.Load();
            }
            catch { }
        }

        private void OnChromeDrag(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        private void OnToggleDbSetting(object sender, RoutedEventArgs e)
        {
            if (!AppState.ServerSetPlanShow)
            {
                SettingPanelHost.Children.Clear();
                var page = new ServerSettingPage();
                // 收起按钮在设置面板内部，必须由登录页负责恢复登录表单，否则右侧会留白
                page.Collapsed += (s, args) => HideSettingPanel();
                SettingPanelHost.Children.Add(page);
                SettingPanelHost.Visibility = Visibility.Visible;
                SignInPanel.Visibility = Visibility.Collapsed;
                AppState.ServerSetPlanShow = true;
            }
            else
            {
                HideSettingPanel();
            }
        }

        /// <summary>关闭数据库设置面板并恢复登录表单。</summary>
        private void HideSettingPanel()
        {
            SettingPanelHost.Children.Clear();
            SettingPanelHost.Visibility = Visibility.Collapsed;
            SignInPanel.Visibility = Visibility.Visible;
            AppState.ServerSetPlanShow = false;
        }


        private void OnExit(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }

        private void OnSignIn(object sender, RoutedEventArgs e)
        {
            BusyIndicator.IsIndeterminate = true;

            if (AppState.ServerSetPlanShow)
                HideSettingPanel();

            ConnectionSettingService.Load();

            if (string.IsNullOrEmpty(AppState.DbConnectInfo))
            {
                MessageBox.Show("数据库连接信息为空，请点击右上角齿轮图标先配置数据库。", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                BusyIndicator.IsIndeterminate = false;
                return;
            }

            string loginName = AccountBox.Text?.Trim();
            string password  = SecretBox.Password;
            string selectedRole = ((ComboBoxItem)RoleCombo.SelectedItem)?.Tag?.ToString() ?? "";

            if (string.IsNullOrEmpty(loginName) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("用户名和密码不能为空。", "提示");
                BusyIndicator.IsIndeterminate = false;
                return;
            }

            // 登录校验、角色一致性、历史密码升级、结构初始化与日志全部由 AuthService 编排（UI 不接触 SQL）
            try
            {
                var outcome = AuthService.Login(loginName, password, selectedRole);
                if (!outcome.Success)
                {
                    MessageBox.Show(outcome.Message, "登录失败");
                    BusyIndicator.IsIndeterminate = false;
                    return;
                }

                AppState.CurrentLoginUser = outcome.User;

                Window main = new MainWindow();
                Application.Current.MainWindow = main;
                Close();
                main.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show("数据库连接失败：\n" + ex.Message +
                                "\n\n请检查：1) MySQL 是否已启动  2) 数据库是否已导入 educational_sys.sql  3) 配置是否正确",
                                "数据库错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BusyIndicator.IsIndeterminate = false;
            }
        }
    }
}
