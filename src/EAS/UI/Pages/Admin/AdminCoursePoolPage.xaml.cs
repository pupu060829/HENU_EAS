using System;
using System.Windows;
using System.Collections.Generic;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员-课程库（UI 层，业务逻辑在 CourseService）。</summary>
    public partial class AdminCoursePoolPage : UserControl
    {
        private static readonly string[] CourseTypes = { "必修", "选修", "公选课" };
        private TextBox _keyword;

        public AdminCoursePoolPage()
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
                UiHelper.AddButton(ToolbarPanel, "新增课程", OnAdd);
                UiHelper.AddButton(ToolbarPanel, "编辑选中", OnEdit);
                UiHelper.AddButton(ToolbarPanel, "删除选中", OnDelete);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                MainListView.MouseDoubleClick += (a, b) => OnEdit();
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = CourseService.ListPool(_keyword == null ? "" : _keyword.Text.Trim());
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "COURSE_ID", 100 }, { "COURSE_NAME", 180 }, { "COURSE_TYPE", 80 },
                        { "CREDIT", 60 }, { "TOTAL_HOURS", 80 }, { "THEORY_HOURS", 80 },
                        { "PRACTICE_HOURS", 90 }, { "TEXTBOOK", 220 }
                    }, "暂无课程数据");
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private static bool TryDecimal(string text, out decimal value)
        {
            value = 0m;
            string s = (text ?? "").Trim();
            if (s.Length == 0) return true;
            return decimal.TryParse(s, out value) && value >= 0m;
        }
        private static bool TryInt(string text, out int value)
        {
            value = 0;
            string s = (text ?? "").Trim();
            if (s.Length == 0) return true;
            return int.TryParse(s, out value) && value >= 0;
        }

        private void OnAdd()
        {
            var v = UiHelper.Input("新增课程",
                DialogField.Text("no", "课程号"),
                DialogField.Text("name", "课程名称"),
                DialogField.Combo("type", "课程类型", "必修", CourseTypes, false),
                DialogField.Text("credit", "学分", "0", false),
                DialogField.Text("total", "总学时", "32", false),
                DialogField.Text("theory", "理论学时", "24", false),
                DialogField.Text("practice", "实践学时", "8", false),
                DialogField.Text("textbook", "教材", "", false));
            if (v == null) return;
            decimal credit; int total, theory, practice;
            if (!TryDecimal(v["credit"], out credit) || !TryInt(v["total"], out total) ||
                !TryInt(v["theory"], out theory) || !TryInt(v["practice"], out practice))
            { UiHelper.Error("学分必须是数字，学时必须是整数，且不能为负数"); return; }
            Show(CourseService.AddCourse(v["no"].Trim(), v["name"], v["type"], credit,
                total, theory, practice, v["textbook"]));
        }

        private void OnEdit()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要编辑的课程"); return; }
            string no = UiHelper.S(row["COURSE_ID"]);
            var info = CourseService.GetPool(no);
            if (info == null) { UiHelper.Info("课程记录不存在，请刷新后重试"); Refresh(); return; }

            var v = UiHelper.Input("编辑课程 - " + no,
                DialogField.Text("name", "课程名称", UiHelper.S(info["COURSE_NAME"])),
                DialogField.Combo("type", "课程类型", UiHelper.S(info["COURSE_TYPE"]), CourseTypes, false),
                DialogField.Text("credit", "学分", UiHelper.S(info["CREDIT"]), false),
                DialogField.Text("total", "总学时", UiHelper.S(info["TOTAL_HOURS"]), false),
                DialogField.Text("theory", "理论学时", UiHelper.S(info["THEORY_HOURS"]), false),
                DialogField.Text("practice", "实践学时", UiHelper.S(info["PRACTICE_HOURS"]), false),
                DialogField.Text("textbook", "教材", UiHelper.S(info["TEXTBOOK"]), false));
            if (v == null) return;
            decimal credit; int total, theory, practice;
            if (!TryDecimal(v["credit"], out credit) || !TryInt(v["total"], out total) ||
                !TryInt(v["theory"], out theory) || !TryInt(v["practice"], out practice))
            { UiHelper.Error("学分必须是数字，学时必须是整数，且不能为负数"); return; }
            Show(CourseService.UpdateCourse(no, v["name"], v["type"], credit,
                total, theory, practice, v["textbook"]));
        }

        private void OnDelete()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要删除的课程"); return; }
            string no = UiHelper.S(row["COURSE_ID"]);
            string name = UiHelper.S(row["COURSE_NAME"]);
            if (!UiHelper.Confirm("确定删除课程《" + name + "》（" + no + "）吗？")) return;
            Show(CourseService.DeleteCourse(no, name));
        }

        private void Show(ServiceResult r)
        {
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            Refresh();
        }
    }
}
