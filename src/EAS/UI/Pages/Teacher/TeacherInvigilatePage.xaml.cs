using EAS.DAL.State;
using EAS.BLL.Services;
using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace EAS.UI.Pages.Teacher
{
    /// <summary>
    /// 监考安排：列出本人监考任务，刷新时检测同日期时段重叠的冲突。
    /// </summary>
    public partial class TeacherInvigilatePage : UserControl
    {
        public TeacherInvigilatePage()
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
                if (u == null) { StatusText.Text = "请先登录"; return; }

                var rows = ExamService.ListMyInvigilation(u.UserId);

                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "EXAM_TYPE", 80 }, { "COURSE_NAME", 180 }, { "STUDENT_NO", 100 },
                        { "EXAM_DATE", 110 },
                        { "START_TIME", 80 }, { "END_TIME", 80 }, { "CLASSROOM", 130 },
                        { "INVIGILATOR_NAME", 150 }, { "STATUS", 80 }
                    },
                    "暂无监考安排", 110);

                if (rows.Count == 0)
                {
                    StatusText.Text = "暂无监考安排";
                    return;
                }

                int groups = ExamService.FindConflicts(rows).Count;
                StatusText.Text = groups == 0
                    ? "共 " + rows.Count + " 场监考，时间无冲突"
                    : "共 " + rows.Count + " 场监考，发现 " + groups + " 组时间冲突，请及时联系教务处调整";
            }
            catch (Exception ex)
            {
                StatusText.Text = "加载失败：" + ex.Message;
            }
        }
    }
}
