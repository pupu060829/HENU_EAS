using EAS.DAL.State;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using EAS.BLL.Services;
using EAS.UI.Pages.Admin;
using EAS.UI.Pages.Shared;
using EAS.UI.Pages.Student;
using EAS.UI.Pages.Teacher;

namespace EAS.UI
{
    /// <summary>
    /// 菜单项 ViewModel（简单 POCO）
    /// </summary>
    public class MenuItemVM
    {
        public string Title        { get; set; }
        public string Icon         { get; set; }
        public string ViewKey      { get; set; } // 对应要加载的视图类型
        public List<MenuItemVM> Children { get; set; } = new List<MenuItemVM>();

        public MenuItemVM(string title, string icon, string viewKey = null)
        {
            Title = title; Icon = icon; ViewKey = viewKey;
        }
    }

    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            Loaded += (s, e) => InitForCurrentUser();
        }

        private void InitForCurrentUser()
        {
            var u = AppState.CurrentLoginUser;
            if (u == null)
            {
                MessageBox.Show("未检测到登录用户，程序将关闭。");
                Application.Current.Shutdown();
                return;
            }

            RoleTag.Text = "[" + (u.Role == "ADMIN" ? "管理员" : u.Role == "TEACHER" ? "教师" : "学生") + "]";
            UserName.Text = $"{u.RealName}（{u.LoginName}）";
            MenuTree.ItemsSource = BuildMenu(u.Role);

            // 默认加载首页
            LoadView("NoticePage");
        }

        private List<MenuItemVM> BuildMenu(string role)
        {
            switch (role)
            {
                case "ADMIN":   return AdminMenu();
                case "TEACHER": return TeacherMenu();
                case "STUDENT": return StudentMenu();
                default:        return new List<MenuItemVM>();
            }
        }

        // ======================= 管理员菜单 =======================
        private List<MenuItemVM> AdminMenu() => new List<MenuItemVM>
        {
            new MenuItemVM("用户管理", "Users")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("学生管理", "Student", "AdminStudentPage"),
                    new MenuItemVM("教师管理", "Teacher", "AdminTeacherPage"),
                } },
            new MenuItemVM("课程管理", "BookEducation")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("课程库管理", "Library", "AdminCoursePoolPage"),
                    new MenuItemVM("开课管理",   "Schedule", "AdminOfferPage"),
                    new MenuItemVM("排课管理",   "Timetable","AdminSchedulePage"),
                    new MenuItemVM("选课管理",   "PlaylistPlay","AdminSelectionPage"),
                } },
            new MenuItemVM("成绩管理", "Achievement")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("成绩统计发布", "ChartBar", "AdminScorePublishPage"),
                } },
            new MenuItemVM("考试管理", "FileDocument")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("考试安排", "Calendar", "AdminExamPage"),
                } },
            new MenuItemVM("学籍管理", "Archive")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("学籍档案", "File", "AdminStudentArchivePage"),
                } },
            new MenuItemVM("申请管理", "PlaylistEdit")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("申请审批", "CheckboxMarked", "AdminApplicationPage"),
                } },
            new MenuItemVM("通知公告", "BellAlert", "AdminNoticePage"),
            new MenuItemVM("系统管理", "Cog")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("操作日志", "History", "AdminLogPage"),
                    new MenuItemVM("数据备份恢复", "Database", "AdminBackupPage"),
                    new MenuItemVM("消息中心", "MessageText", "MessagePage"),
                } },
        };

        // ======================= 教师菜单 =======================
        private List<MenuItemVM> TeacherMenu() => new List<MenuItemVM>
        {
            new MenuItemVM("个人信息", "Account", "TeacherInfoPage"),
            new MenuItemVM("我的课表", "Timetable", "TeacherSchedulePage"),
            new MenuItemVM("成绩管理", "Achievement")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("成绩录入提交", "PencilOutline", "TeacherScoreInputPage"),
                    new MenuItemVM("成绩导出结果", "FileExcel",   "TeacherScoreExportPage"),
                } },
            new MenuItemVM("监考安排", "ClipboardTextClockOutline", "TeacherInvigilatePage"),
            new MenuItemVM("调停课申请", "AlertCircle", "TeacherApplicationPage"),
            new MenuItemVM("消息中心", "MessageText", "MessagePage"),
            new MenuItemVM("通知公告", "BellAlert", "NoticePage"),
        };

        // ======================= 学生菜单 =======================
        private List<MenuItemVM> StudentMenu() => new List<MenuItemVM>
        {
            new MenuItemVM("选课管理", "PlaylistPlay")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("选课",       "PlusBox",     "StudentSelectCoursePage"),
                    new MenuItemVM("退课",       "MinusBox",    "StudentDropCoursePage"),
                    new MenuItemVM("选课结果查询","ClipboardCheck", "StudentMySelectionPage"),
                } },
            new MenuItemVM("我的课表", "Timetable", "StudentSchedulePage"),
            new MenuItemVM("课程信息查询", "BookOpen", "StudentCourseInfoPage"),
            new MenuItemVM("学籍信息", "AccountBox", "StudentInfoPage"),
            new MenuItemVM("成绩查询", "Certificate", "StudentScorePage"),
            new MenuItemVM("考试安排", "CalendarClock", "StudentExamPage"),
            new MenuItemVM("我的申请", "FileDocument")
            { Children = new List<MenuItemVM>
                {
                    new MenuItemVM("重修", "Refresh",  "StudentRebuildPage"),
                    new MenuItemVM("缓考", "TimerOff", "StudentDelayExamPage"),
                    new MenuItemVM("免修", "BlockHelper", "StudentExemptPage"),
                } },
            new MenuItemVM("消息中心", "MessageText", "MessagePage"),
            new MenuItemVM("通知公告", "BellAlert", "NoticePage"),
        };

        // ======================= 菜单点击 =======================
        private void MenuTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            if (e.NewValue is MenuItemVM item && !string.IsNullOrEmpty(item.ViewKey))
                LoadView(item.ViewKey);
        }

        private void LoadView(string key)
        {
            ContentHost.Children.Clear();
            FrameworkElement view = CreateView(key);
            if (view != null)
                ContentHost.Children.Add(view);
            else
                ContentHost.Children.Add(new TextBlock
                {
                    Text = $"视图未实现：{key}",
                    Foreground = System.Windows.Media.Brushes.Gray,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
        }

        /// <summary>简单工厂：根据 key 创建对应 View</summary>
        private FrameworkElement CreateView(string key)
        {
            switch (key)
            {
                // ============ 管理员 ============
                case "AdminStudentPage":       return new AdminStudentPage();
                case "AdminTeacherPage":       return new AdminTeacherPage();
                case "AdminCoursePoolPage":    return new AdminCoursePoolPage();
                case "AdminOfferPage":         return new AdminOfferPage();
                case "AdminSchedulePage":      return new AdminSchedulePage();
                case "AdminSelectionPage":     return new AdminSelectionPage();
                case "AdminScorePublishPage":  return new AdminScorePublishPage();
                case "AdminExamPage":          return new AdminExamPage();
                case "AdminStudentArchivePage":return new AdminStudentArchivePage();
                case "AdminApplicationPage":   return new AdminApplicationPage();
                case "AdminNoticePage":        return new AdminNoticePage();

                // ============ 教师 ============
                case "TeacherInfoPage":        return new TeacherInfoPage();
                case "TeacherSchedulePage":    return new TeacherSchedulePage();
                case "TeacherScoreInputPage":  return new TeacherScoreInputPage();
                case "TeacherScoreExportPage": return new TeacherScoreExportPage();
                case "TeacherInvigilatePage":  return new TeacherInvigilatePage();
                case "TeacherApplicationPage": return new TeacherApplicationPage();

                // ============ 学生 ============
                case "StudentSelectCoursePage":  return new StudentSelectCoursePage();
                case "StudentDropCoursePage":    return new StudentDropCoursePage();
                case "StudentMySelectionPage":   return new StudentMySelectionPage();
                case "StudentSchedulePage":      return new StudentSchedulePage();
                case "StudentCourseInfoPage":    return new StudentCourseInfoPage();
                case "StudentInfoPage":          return new StudentInfoPage();
                case "StudentScorePage":         return new StudentScorePage();
                case "StudentExamPage":          return new StudentExamPage();
                case "StudentRebuildPage":       return new StudentRebuildPage();
                case "StudentDelayExamPage":     return new StudentDelayExamPage();
                case "StudentExemptPage":        return new StudentExemptPage();

                // ============ 公共 ============
                case "NoticePage":               return new NoticePage();
                case "MessagePage":              return new MessagePage();
                case "AdminLogPage":             return new AdminLogPage();
                case "AdminBackupPage":          return new AdminBackupPage();

                default: return null;
            }
        }

        // ======================= 修改密码 / 退出 =======================
        private void ChangePassword_OnClick(object sender, RoutedEventArgs e)
        {
            var dlg = new ChangePasswordDialog();
            if (dlg.ShowDialog() == true)
            {
                var u = AppState.CurrentLoginUser;
                var r = AuthService.ChangePassword(u.UserId, u.RealName, dlg.NewPassword);
                MessageBox.Show(r.Success ? "密码修改成功！" : r.Message, "提示");
            }
        }

        private void Logout_OnClick(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("确定要退出登录吗？", "退出", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
            {
                var u = AppState.CurrentLoginUser;
                if (u != null) SystemService.Log("退出登录", "", u.RealName + " 退出教务管理系统");
                AppState.CurrentLoginUser = null;
                var login = new Login();
                Application.Current.MainWindow = login;
                Close();
                login.Show();
            }
        }
    }
}
