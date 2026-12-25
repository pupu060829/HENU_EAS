using System;
using System.Windows;
using System.Collections.Generic;
using System.Windows.Controls;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员选课管理（UI 层，业务逻辑在 SelectionService / SystemService）。</summary>
    public partial class AdminSelectionPage : UserControl
    {
        private TextBox _keyword;

        public AdminSelectionPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                _keyword = new TextBox
                {
                    Width = 160, Height = 28, Margin = new Thickness(6, 0, 6, 0),
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                ToolbarPanel.Children.Add(_keyword);
                UiHelper.AddButton(ToolbarPanel, "查询", Refresh);
                UiHelper.AddButton(ToolbarPanel, "强制退课", ForceDrop);
                UiHelper.AddButton(ToolbarPanel, "开放/关闭选课", ToggleSelection);
                UiHelper.AddButton(ToolbarPanel, "设置当前学期", SetSemester);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var rows = SelectionService.ListAll(_keyword == null ? "" : _keyword.Text.Trim());
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "STUDENT_NO", 100 }, { "STUDENT_NAME", 90 }, { "COURSE_ID", 80 },
                        { "COURSE_NAME", 160 }, { "TEACHER_NAME", 90 }, { "CREDIT", 60 },
                        { "STATUS", 70 }, { "SELECT_TIME", 150 }, { "SELECT_ID", 0 }, { "OFFER_ID", 0 }
                    }, "暂无选课记录", 110);
                StatusText.Text = "选课状态：" + (SystemService.SelectionOpen() ? "开放" : "关闭") +
                                  "；当前学期：" + SystemService.CurrentSemester() +
                                  "；共 " + rows.Count + " 条记录";
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private void ForceDrop()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择一条选课记录"); return; }
            string studentNo = UiHelper.S(row["STUDENT_NO"]);
            string courseName = UiHelper.S(row["COURSE_NAME"]);
            if (!UiHelper.Confirm("确定强制学生 " + studentNo + " 退选《" + courseName + "》吗？")) return;
            try
            {
                var r = SelectionService.ForceDrop(UiHelper.S(row["SELECT_ID"]), UiHelper.S(row["OFFER_ID"]),
                    studentNo, courseName, UiHelper.S(row["STATUS"]));
                Refresh();
                if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            }
            catch (Exception ex) { UiHelper.Error("强制退课失败：" + ex.Message); }
        }

        private void ToggleSelection()
        {
            try
            {
                bool open = SystemService.SelectionOpen();
                if (open && !UiHelper.Confirm("当前选课为开放状态，确定关闭选课吗？")) return;
                var r = SystemService.ToggleSelection();
                Refresh();
                if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            }
            catch (Exception ex) { UiHelper.Error("操作失败：" + ex.Message); }
        }

        private void SetSemester()
        {
            try
            {
                var values = UiHelper.Input("设置当前学期",
                    DialogField.Text("semester", "学期（如 2024-2025-1）", SystemService.CurrentSemester()));
                if (values == null) return;
                var r = SystemService.SetSemester((values["semester"] ?? "").Trim());
                Refresh();
                if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            }
            catch (Exception ex) { UiHelper.Error("设置失败：" + ex.Message); }
        }
    }
}
