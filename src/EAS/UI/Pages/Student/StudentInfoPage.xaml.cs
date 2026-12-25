using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 学籍信息：以“项目 / 内容”两列展示本人学籍档案，并允许修改联系方式。
    /// </summary>
    public partial class StudentInfoPage : UserControl
    {
        public StudentInfoPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "修改联系方式", EditContact);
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

                var s = StudentService.GetSelf(u.RefId);

                var rows = new List<Dictionary<string, object>>();
                var widths = new Dictionary<string, int> { { "项目", 160 }, { "内容", 520 } };

                if (s == null)
                {
                    UiHelper.Fill(MainListView, StatusText, rows, widths, "未找到学籍信息", 200);
                    return;
                }

                AddRow(rows, "学号", UiHelper.S(s["STUDENT_NO"]));
                AddRow(rows, "姓名", UiHelper.S(s["STUDENT_NAME"]));
                AddRow(rows, "性别", UiHelper.S(s["SEX"]));
                AddRow(rows, "专业", UiHelper.S(s["MAJOR_NAME"]));
                AddRow(rows, "系部", UiHelper.S(s["SYSTEM_NAME"]));
                AddRow(rows, "年级", UiHelper.S(s["GRADE"]));
                AddRow(rows, "班级", UiHelper.S(s["CLASS_NAME"]));
                AddRow(rows, "层次", UiHelper.S(s["STUDENT_LEVEL"]));
                AddRow(rows, "政治面貌", UiHelper.S(s["POLITICS"]));
                AddRow(rows, "民族", UiHelper.S(s["NATION"]));
                AddRow(rows, "出生日期", DateText(s["BIRTHDAY"]));
                AddRow(rows, "身份证号", UiHelper.S(s["ID_CARD"]));
                AddRow(rows, "联系电话", UiHelper.S(s["PHONE"]));
                AddRow(rows, "电子邮箱", UiHelper.S(s["EMAIL"]));
                AddRow(rows, "家庭住址", UiHelper.S(s["ADDRESS"]));
                AddRow(rows, "入学日期", DateText(s["ENROLLMENT_DATE"]));
                AddRow(rows, "学籍状态", UiHelper.S(s["STATUS"]));

                UiHelper.Fill(MainListView, StatusText, rows, widths, "未找到学籍信息", 200);
                StatusText.Text = "学籍信息：" + UiHelper.S(s["STUDENT_NAME"]) + "（" + UiHelper.S(s["STUDENT_NO"]) + "）";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void EditContact()
        {
            var u = AppState.CurrentLoginUser;
            if (u == null) { UiHelper.Info("请先登录"); return; }

            try
            {
                var info = StudentService.GetSelf(u.RefId);
                if (info == null) { UiHelper.Info("未找到学籍信息，无法修改联系方式"); return; }

                var vals = UiHelper.Input("修改联系方式",
                    DialogField.Text("PHONE", "联系电话", UiHelper.S(info["PHONE"]), false),
                    DialogField.Text("EMAIL", "电子邮箱", UiHelper.S(info["EMAIL"]), false),
                    DialogField.Text("ADDRESS", "家庭住址", UiHelper.S(info["ADDRESS"]), false));
                if (vals == null) return;

                var r = StudentService.UpdateContact(u.RefId, vals["PHONE"], vals["EMAIL"], vals["ADDRESS"]);
                UiHelper.Info(r.Message);
                Refresh();
            }
            catch (Exception ex)
            {
                UiHelper.Error("修改失败：" + ex.Message);
            }
        }

        private static void AddRow(List<Dictionary<string, object>> rows, string name, string value)
        {
            rows.Add(new Dictionary<string, object> { { "项目", name }, { "内容", value ?? "" } });
        }

        private static string DateText(object value)
        {
            if (value is DateTime) return ((DateTime)value).ToString("yyyy-MM-dd");
            return UiHelper.S(value);
        }
    }
}
