using System;
using System.Windows;
using System.Collections.Generic;
using System.Text;
using System.Windows.Controls;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员学籍档案（UI 层，业务逻辑在 StudentService）。</summary>
    public partial class AdminStudentArchivePage : UserControl
    {
        private TextBox _keyword;

        public AdminStudentArchivePage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _keyword = new TextBox
                {
                    Width = 160, Height = 28, Margin = new Thickness(6, 0, 0, 0),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                ToolbarPanel.Children.Add(_keyword);
                UiHelper.AddButton(ToolbarPanel, "查询", Refresh);
                UiHelper.AddButton(ToolbarPanel, "查看档案", ShowDetail);
                UiHelper.AddButton(ToolbarPanel, "学籍变动", ChangeStatus);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                MainListView.MouseDoubleClick += (a, b) => ShowDetail();
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = StudentService.ListArchive(_keyword == null ? "" : _keyword.Text.Trim());
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "STUDENT_NO", 100 }, { "STUDENT_NAME", 90 }, { "SEX", 50 },
                        { "MAJOR_NAME", 150 }, { "SYSTEM_NAME", 100 }, { "GRADE", 60 },
                        { "CLASS_NAME", 90 }, { "STUDENT_LEVEL", 60 }, { "POLITICS", 70 },
                        { "NATION", 60 }, { "BIRTHDAY", 90 }, { "ID_CARD", 160 },
                        { "PHONE", 110 }, { "EMAIL", 150 }, { "ADDRESS", 180 },
                        { "ENROLLMENT_DATE", 90 }, { "STATUS", 70 }, { "ID", 0 }
                    }, "暂无学籍记录", 100);
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private static string DateText(object v)
        {
            if (v is DateTime) return ((DateTime)v).ToString("yyyy-MM-dd");
            string s = UiHelper.S(v);
            int idx = s.IndexOf(' ');
            return idx > 0 ? s.Substring(0, idx) : s;
        }

        private void ShowDetail()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一名学生"); return; }
            try
            {
                var s = StudentService.GetArchiveById(UiHelper.S(row["ID"]));
                if (s == null) { UiHelper.Info("学生档案不存在"); return; }
                var sb = new StringBuilder();
                sb.AppendLine("学号：" + UiHelper.S(s["STUDENT_NO"]));
                sb.AppendLine("姓名：" + UiHelper.S(s["STUDENT_NAME"]));
                sb.AppendLine("性别：" + UiHelper.S(s["SEX"]));
                sb.AppendLine("专业：" + UiHelper.S(s["MAJOR_NAME"]) + "（专业代码：" + UiHelper.S(s["MAJORNUM"]) + "）");
                sb.AppendLine("系部：" + UiHelper.S(s["SYSTEM_NAME"]));
                sb.AppendLine("年级：" + UiHelper.S(s["GRADE"]) + "    班级：" + UiHelper.S(s["CLASS_NAME"]));
                sb.AppendLine("层次：" + UiHelper.S(s["STUDENT_LEVEL"]));
                sb.AppendLine("政治面貌：" + UiHelper.S(s["POLITICS"]) + "    民族：" + UiHelper.S(s["NATION"]));
                sb.AppendLine("出生日期：" + DateText(s["BIRTHDAY"]));
                sb.AppendLine("身份证号：" + UiHelper.S(s["ID_CARD"]));
                sb.AppendLine("联系电话：" + UiHelper.S(s["PHONE"]));
                sb.AppendLine("电子邮箱：" + UiHelper.S(s["EMAIL"]));
                sb.AppendLine("家庭住址：" + UiHelper.S(s["ADDRESS"]));
                sb.AppendLine("入学日期：" + DateText(s["ENROLLMENT_DATE"]));
                sb.AppendLine("学籍状态：" + UiHelper.S(s["STATUS"]));
                UiHelper.Detail("学生档案 - " + UiHelper.S(s["STUDENT_NAME"]), sb.ToString());
            }
            catch (Exception ex) { UiHelper.Error("查询失败：" + ex.Message); }
        }

        private void ChangeStatus()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一名学生"); return; }
            string id = UiHelper.S(row["ID"]);
            string studentNo = UiHelper.S(row["STUDENT_NO"]);
            string studentName = UiHelper.S(row["STUDENT_NAME"]);
            string current = UiHelper.S(row["STATUS"]);

            var values = UiHelper.Input("学籍变动 - " + studentName,
                DialogField.Combo("status", "新状态", current, new[] { "在读", "休学", "退学", "毕业" }),
                DialogField.Multiline("note", "变动说明（可空）", "", false));
            if (values == null) return;
            string status = (values["status"] ?? "").Trim();
            string note = (values["note"] ?? "").Trim();
            try
            {
                var r = StudentService.ChangeStatus(id, studentNo, studentName, current, status, note);
                if (r.Success) UiHelper.Info(r.Message); else UiHelper.Info(r.Message);
                Refresh();
            }
            catch (Exception ex) { UiHelper.Error("学籍变动失败：" + ex.Message); }
        }
    }
}
