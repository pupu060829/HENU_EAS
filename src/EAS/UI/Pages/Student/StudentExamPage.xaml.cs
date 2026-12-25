using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace EAS.UI.Pages.Student
{
    /// <summary>
    /// 我的考试：列出已选课程的考试安排，并检测同一天时间段重叠的考试冲突。
    /// </summary>
    public partial class StudentExamPage : UserControl
    {
        private List<Dictionary<string, object>> _rows = new List<Dictionary<string, object>>();

        public StudentExamPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "冲突检查", OnCheckConflict);
                UiHelper.AddButton(ToolbarPanel, "刷新", Refresh);
                Refresh();
            };
        }

        private void Refresh()
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                if (u == null || u.Role != "STUDENT") { StatusText.Text = "仅学生可查看本人考试安排"; return; }

                _rows = ExamService.ListMyExams(u.UserId);

                UiHelper.Fill(MainListView, StatusText, _rows,
                    new Dictionary<string, int>
                    {
                        { "EXAM_TYPE", 80 }, { "COURSE_NAME", 160 }, { "EXAM_DATE", 110 },
                        { "START_TIME", 80 }, { "END_TIME", 80 }, { "CLASSROOM", 120 },
                        { "INVIGILATOR_NAME", 140 }, { "STATUS", 80 }, { "EXAM_NOTE", 220 }
                    }, "暂无考试安排", 100);

                int conflicts = FindConflicts(_rows).Count;
                int defer = 0;
                foreach (var r in _rows)
                    if (UiHelper.S(r["EXAM_TYPE"]) == "缓考") defer++;
                string deferText = defer > 0 ? "（含 " + defer + " 场本人缓考）" : "";

                StatusText.Text = conflicts > 0
                    ? "存在 " + conflicts + " 组考试时间冲突，请及时联系教务处"
                    : "无冲突，共 " + _rows.Count + " 场考试" + deferText;
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }

        private void OnCheckConflict()
        {
            var list = FindConflicts(_rows);
            if (list.Count == 0)
            {
                StatusText.Text = "无冲突，共 " + _rows.Count + " 场考试";
                UiHelper.Info("未发现考试时间冲突");
                return;
            }

            StatusText.Text = "存在 " + list.Count + " 组考试时间冲突，请及时联系教务处";
            var sb = new StringBuilder();
            sb.AppendLine("检测到以下考试时间冲突：");
            sb.AppendLine();
            foreach (var line in list) sb.AppendLine(line);
            UiHelper.Detail("考试时间冲突", sb.ToString());
        }

        private static List<string> FindConflicts(List<Dictionary<string, object>> rows)
            => ExamService.FindConflicts(rows);
    }
}
