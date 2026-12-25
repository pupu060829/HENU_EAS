using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 我的选课：展示全部选课记录（已选 / 已退 / 候补）及学分汇总。
    /// </summary>
    public partial class StudentMySelectionPage : UserControl
    {
        public StudentMySelectionPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可查看本人选课记录"; return; }

                var rows = SelectionService.ListMyAll(u.UserId);

                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "COURSE_ID", 80 }, { "COURSE_NAME", 160 }, { "TEACHER_NAME", 90 },
                        { "CREDIT", 60 }, { "SEMESTER", 110 }, { "STATUS", 70 },
                        { "SELECT_TIME", 150 }, { "TIME_INFO", 220 }
                    }, "暂无选课记录", 100);

                int selected = 0, wait = 0;
                decimal credits = 0m;
                foreach (var r in rows)
                {
                    string st = UiHelper.S(r["STATUS"]);
                    if (st == "已选")
                    {
                        selected++;
                        credits += UiHelper.Dec(r["CREDIT"]);
                    }
                    else if (st == "候补")
                    {
                        wait++;
                    }
                }
                StatusText.Text = "已选 " + selected + " 门，合计 " + credits.ToString("0.0") + " 学分，候补 " + wait + " 门";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }
    }
}
