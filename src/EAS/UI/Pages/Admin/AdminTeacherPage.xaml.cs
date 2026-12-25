using System;
using System.Windows;
using System.Collections.Generic;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员-教师管理（UI 层，业务逻辑在 TeacherService）。</summary>
    public partial class AdminTeacherPage : UserControl
    {
        private TextBox _keyword;

        public AdminTeacherPage()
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
                UiHelper.AddButton(ToolbarPanel, "新增教师", OnAdd);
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
                var rows = TeacherService.ListBrief(_keyword == null ? "" : _keyword.Text.Trim());
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "TEACHER_ID", 100 }, { "TEACHER_NAME", 90 }, { "TEACHER_SEX", 60 },
                        { "TITLE_CN", 90 }, { "DEPARTMENT", 130 }, { "PHONE", 110 },
                        { "EMAIL", 160 }, { "TEACHER_NOTE", 200 }
                    }, "暂无教师数据");
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private void OnAdd()
        {
            var v = UiHelper.Input("新增教师",
                DialogField.Text("no", "教师编号"),
                DialogField.Text("name", "姓名"),
                DialogField.Combo("sex", "性别", "男", new[] { "男", "女" }, false),
                DialogField.Text("title", "职称", "", false),
                DialogField.Text("dept", "所属系部", "", false),
                DialogField.Text("phone", "电话", "", false),
                DialogField.Text("email", "邮箱", "", false),
                DialogField.Text("note", "备注", "", false));
            if (v == null) return;
            Show(TeacherService.Add(v["no"].Trim(), v["name"].Trim(), v["sex"], v["title"],
                v["dept"], v["phone"], v["email"], v["note"]));
        }

        private void OnEdit()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要编辑的教师"); return; }
            string no = UiHelper.S(row["TEACHER_ID"]);
            var info = TeacherService.GetById(no);
            if (info == null) { UiHelper.Info("教师记录不存在，请刷新后重试"); Refresh(); return; }

            var v = UiHelper.Input("编辑教师 - " + no + " " + UiHelper.S(info["TEACHER_NAME"]),
                DialogField.Text("name", "姓名", UiHelper.S(info["TEACHER_NAME"])),
                DialogField.Combo("sex", "性别", UiHelper.S(info["TEACHER_SEX"]), new[] { "男", "女" }, false),
                DialogField.Text("title", "职称", UiHelper.S(info["TITLE"]), false),
                DialogField.Text("dept", "所属系部", UiHelper.S(info["DEPARTMENT"]), false),
                DialogField.Text("phone", "电话", UiHelper.S(info["PHONE"]), false),
                DialogField.Text("email", "邮箱", UiHelper.S(info["EMAIL"]), false),
                DialogField.Text("note", "备注", UiHelper.S(info["TEACHER_NOTE"]), false));
            if (v == null) return;
            Show(TeacherService.Update(no, v["name"], v["sex"], v["title"], v["dept"],
                v["phone"], v["email"], v["note"]));
        }

        private void OnDelete()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要删除的教师"); return; }
            string no = UiHelper.S(row["TEACHER_ID"]);
            string name = UiHelper.S(row["TEACHER_NAME"]);
            if (!UiHelper.Confirm("确定删除教师 " + name + "（" + no + "）吗？\n删除后该教师将无法登录系统。")) return;
            Show(TeacherService.Delete(no, name));
        }

        private void OnResetPassword()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要重置密码的教师"); return; }
            string no = UiHelper.S(row["TEACHER_ID"]);
            string name = UiHelper.S(row["TEACHER_NAME"]);
            if (!UiHelper.Confirm("确定将 " + name + "（" + no + "）的密码重置为 123456 吗？")) return;
            Show(TeacherService.ResetPassword(no, name));
        }

        private void Show(ServiceResult r)
        {
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message, "无法删除");
            Refresh();
        }
    }
}
