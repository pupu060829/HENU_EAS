using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace EAS.UI.Pages.Teacher
{
    /// <summary>
    /// 教师个人信息：以“项目 / 内容”两列展示本人档案，可维护电话、邮箱、备注。
    /// </summary>
    public partial class TeacherInfoPage : UserControl
    {
        public TeacherInfoPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "修改信息", OnEdit);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null) { StatusText.Text = "请先登录"; return; }

                var t = TeacherService.GetSelf(u.UserId);

                var rows = new List<Dictionary<string, object>>();
                var widths = new Dictionary<string, int> { { "项目", 160 }, { "内容", 520 } };
                if (t == null)
                {
                    UiHelper.Fill(MainListView, StatusText, rows, widths, "未找到教师信息", 240);
                    return;
                }

                AddRow(rows, "教师编号", t["TEACHER_ID"]);
                AddRow(rows, "姓名", t["TEACHER_NAME"]);
                AddRow(rows, "性别", t["TEACHER_SEX"]);
                AddRow(rows, "职称", t["TITLE"]);
                AddRow(rows, "所属系部", t["DEPARTMENT"]);
                AddRow(rows, "电话", t["PHONE"]);
                AddRow(rows, "邮箱", t["EMAIL"]);
                AddRow(rows, "备注", t["TEACHER_NOTE"]);

                UiHelper.Fill(MainListView, StatusText, rows, widths, "未找到教师信息", 240);
                StatusText.Text = "教师 " + UiHelper.S(t["TEACHER_NAME"]) + "（" + UiHelper.S(t["TEACHER_ID"]) + "）　共 " + rows.Count + " 项";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void OnEdit()
        {
            var u = AppState.CurrentLoginUser;
            if (u == null) { UiHelper.Info("请先登录"); return; }
            try
            {
                var t = TeacherService.GetContact(u.UserId);
                if (t == null) { UiHelper.Info("未找到教师信息"); return; }

                var v = UiHelper.Input("修改联系方式",
                    DialogField.Text("PHONE", "电话", UiHelper.S(t["PHONE"]), false),
                    DialogField.Text("EMAIL", "邮箱", UiHelper.S(t["EMAIL"]), false),
                    DialogField.Multiline("NOTE", "备注", UiHelper.S(t["TEACHER_NOTE"]), false));
                if (v == null) return;

                var r = TeacherService.UpdateContact(u.UserId, v["PHONE"], v["EMAIL"], v["NOTE"]);
                UiHelper.Info(r.Message);
                Refresh();
            }
            catch (Exception ex)
            {
                UiHelper.Error("保存失败：" + ex.Message);
            }
        }

        private static void AddRow(List<Dictionary<string, object>> rows, string item, object value)
        {
            var r = new Dictionary<string, object>();
            r["项目"] = item;
            r["内容"] = UiHelper.S(value);
            rows.Add(r);
        }
    }
}
