using System;
using System.Windows;
using System.Collections.Generic;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员-学生管理：学籍维护与登录账号同步（UI 层，业务逻辑在 StudentService）。</summary>
    public partial class AdminStudentPage : UserControl
    {
        private TextBox _keyword;

        public AdminStudentPage()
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
                UiHelper.AddButton(ToolbarPanel, "新增学生", OnAdd);
                UiHelper.AddButton(ToolbarPanel, "编辑选中", OnEdit);
                UiHelper.AddButton(ToolbarPanel, "删除选中", OnDelete);
                UiHelper.AddButton(ToolbarPanel, "重置密码", OnResetPassword);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                MainListView.MouseDoubleClick += (a, b) => OnEdit();
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = StudentService.ListBrief(_keyword == null ? "" : _keyword.Text.Trim());
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "ID", 0 }, { "STUDENT_NO", 110 }, { "STUDENT_NAME", 90 }, { "SEX", 60 },
                        { "MAJOR_NAME", 130 }, { "SYSTEM_NAME", 120 }, { "GRADE", 70 },
                        { "CLASS_NAME", 100 }, { "STUDENT_LEVEL", 70 }, { "PHONE", 110 }, { "STATUS", 80 }
                    }, "暂无学生数据");
                if (MainListView.View is GridView gv)
                    foreach (GridViewColumn col in gv.Columns)
                        if (UiHelper.S(col.Header) == "状态") col.Header = "学籍状态";
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private void OnAdd()
        {
            var v = UiHelper.Input("新增学生",
                DialogField.Text("no", "学号"),
                DialogField.Text("name", "姓名"),
                DialogField.Combo("sex", "性别", "男", new[] { "男", "女" }, false),
                DialogField.Text("major", "专业", "", false),
                DialogField.Text("dept", "系部", "", false),
                DialogField.Text("grade", "年级", "", false),
                DialogField.Text("class", "班级", "", false),
                DialogField.Combo("level", "层次", "本科", new[] { "本科", "专科" }, false),
                DialogField.Text("phone", "电话", "", false),
                DialogField.Text("email", "邮箱", "", false),
                DialogField.Date("enroll", "入学日期", "", false),
                DialogField.Combo("status", "学籍状态", "在读", new[] { "在读", "休学", "退学", "毕业" }, false));
            if (v == null) return;
            Show(StudentService.Add(v["no"].Trim(), v["name"].Trim(), v["sex"], v["major"], v["dept"],
                v["grade"], v["class"], v["level"], v["phone"], v["email"], v["enroll"], v["status"]));
        }

        private void OnEdit()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要编辑的学生"); return; }
            string no = UiHelper.S(row["STUDENT_NO"]);
            var info = StudentService.GetByNo(no);
            if (info == null) { UiHelper.Info("学生记录不存在，请刷新后重试"); Refresh(); return; }

            var v = UiHelper.Input("编辑学生 - " + no + " " + UiHelper.S(info["STUDENT_NAME"]),
                DialogField.Text("name", "姓名", UiHelper.S(info["STUDENT_NAME"])),
                DialogField.Combo("sex", "性别", UiHelper.S(info["SEX"]), new[] { "男", "女" }, false),
                DialogField.Text("major", "专业", UiHelper.S(info["MAJOR_NAME"]), false),
                DialogField.Text("dept", "系部", UiHelper.S(info["SYSTEM_NAME"]), false),
                DialogField.Text("grade", "年级", UiHelper.S(info["GRADE"]), false),
                DialogField.Text("class", "班级", UiHelper.S(info["CLASS_NAME"]), false),
                DialogField.Combo("level", "层次", UiHelper.S(info["STUDENT_LEVEL"]), new[] { "本科", "专科" }, false),
                DialogField.Text("phone", "电话", UiHelper.S(info["PHONE"]), false),
                DialogField.Text("email", "邮箱", UiHelper.S(info["EMAIL"]), false),
                DialogField.Date("enroll", "入学日期", UiHelper.S(info["ENROLLMENT_DATE"]), false),
                DialogField.Combo("status", "学籍状态", UiHelper.S(info["STATUS"]), new[] { "在读", "休学", "退学", "毕业" }, false));
            if (v == null) return;
            Show(StudentService.Update(no, v["name"], v["sex"], v["major"], v["dept"], v["grade"],
                v["class"], v["level"], v["phone"], v["email"], v["enroll"], v["status"]));
        }

        private void OnDelete()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要删除的学生"); return; }
            string no = UiHelper.S(row["STUDENT_NO"]);
            string name = UiHelper.S(row["STUDENT_NAME"]);
            if (!UiHelper.Confirm("确定删除学生 " + name + "（" + no + "）吗？\n删除后该学生将无法登录系统。")) return;
            Show(StudentService.Delete(no, name));
        }

        private void OnResetPassword()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要重置密码的学生"); return; }
            string no = UiHelper.S(row["STUDENT_NO"]);
            string name = UiHelper.S(row["STUDENT_NAME"]);
            if (!UiHelper.Confirm("确定将 " + name + "（" + no + "）的密码重置为 123456 吗？")) return;
            Show(StudentService.ResetPassword(no, name));
        }

        private void Show(ServiceResult r)
        {
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            Refresh();
        }
    }
}
