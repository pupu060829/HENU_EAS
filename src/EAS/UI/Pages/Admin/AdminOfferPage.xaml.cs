using System;
using System.Collections.Generic;
using System.Windows.Controls;
using EAS.BLL;
using EAS.BLL.Services;

namespace EAS.UI.Pages.Admin
{
    /// <summary>管理员-开课管理（UI 层，业务逻辑在 CourseService）。</summary>
    public partial class AdminOfferPage : UserControl
    {
        public AdminOfferPage()
        {
            InitializeComponent();
            Loaded += (s, e) =>
            {
                if (ToolbarPanel.Children.Count > 0) return;
                UiHelper.AddButton(ToolbarPanel, "新增开课", OnAdd);
                UiHelper.AddButton(ToolbarPanel, "编辑选中", OnEdit);
                UiHelper.AddButton(ToolbarPanel, "审核开课", OnApprove);
                UiHelper.AddButton(ToolbarPanel, "结课", OnFinish);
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
                var rows = CourseService.ListOffers();
                UiHelper.Fill(MainListView, StatusText, rows,
                    new Dictionary<string, int>
                    {
                        { "OFFER_ID", 100 }, { "COURSE_ID", 90 }, { "COURSE_NAME", 170 }, { "SEMESTER", 110 },
                        { "TEACHER_NAME", 90 }, { "CREDIT", 60 }, { "MAX_STUDENTS", 60 }, { "ENROLLED", 60 },
                        { "CLASS_LOCATION", 130 }, { "STATUS", 80 }
                    }, "暂无开课记录");
            }
            catch (Exception ex) { StatusText.Text = "加载失败：" + ex.Message; }
        }

        private static List<string> CourseOptions(Dictionary<string, string> map)
        {
            map.Clear();
            var options = new List<string>();
            foreach (var c in CourseService.ListPoolOptions())
            {
                string text = UiHelper.S(c["COURSE_ID"]) + " " + UiHelper.S(c["COURSE_NAME"]);
                if (map.ContainsKey(text)) continue;
                options.Add(text); map[text] = UiHelper.S(c["COURSE_ID"]);
            }
            return options;
        }

        private static List<string> TeacherOptions(Dictionary<string, string> map)
        {
            map.Clear();
            map["暂无"] = "";
            var options = new List<string> { "暂无" };
            foreach (var t in CourseService.ListTeacherOptions())
            {
                string text = UiHelper.S(t["TEACHER_ID"]) + " " + UiHelper.S(t["TEACHER_NAME"]);
                if (map.ContainsKey(text)) continue;
                options.Add(text); map[text] = UiHelper.S(t["TEACHER_ID"]);
            }
            return options;
        }

        private void OnAdd()
        {
            var courseMap = new Dictionary<string, string>();
            var courseOptions = CourseOptions(courseMap);
            if (courseOptions.Count == 0) { UiHelper.Info("课程库为空，请先在课程库中新增课程"); return; }
            var teacherMap = new Dictionary<string, string>();
            var teacherOptions = TeacherOptions(teacherMap);

            var v = UiHelper.Input("新增开课（提交后状态为“待开课”，需审核）",
                DialogField.Combo("course", "课程", courseOptions[0], courseOptions),
                DialogField.Combo("teacher", "授课教师", "暂无", teacherOptions, false),
                DialogField.Text("semester", "学期", SystemService.CurrentSemester()),
                DialogField.Text("max", "容量", "60"),
                DialogField.Text("room", "上课地点", "", false));
            if (v == null) return;

            string courseId;
            if (!courseMap.TryGetValue(v["course"], out courseId)) courseId = (v["course"] ?? "").Split(' ')[0];
            string teacherId;
            if (!teacherMap.TryGetValue(v["teacher"], out teacherId)) teacherId = "";
            int max;
            if (!int.TryParse((v["max"] ?? "").Trim(), out max) || max <= 0)
            { UiHelper.Error("容量必须是大于 0 的整数"); return; }
            Show(CourseService.AddOffer(courseId, teacherId, (v["semester"] ?? "").Trim(), max, v["room"]));
        }

        private void OnEdit()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要编辑的开课记录"); return; }
            string offerId = UiHelper.S(row["OFFER_ID"]);
            var info = CourseService.GetOffer(offerId);
            if (info == null) { UiHelper.Info("开课记录不存在，请刷新后重试"); Refresh(); return; }

            var teacherMap = new Dictionary<string, string>();
            var teacherOptions = TeacherOptions(teacherMap);
            string currentTeacherId = UiHelper.S(info["TEACHER_ID"]);
            string currentTeacher = "暂无";
            if (currentTeacherId.Length > 0)
            {
                currentTeacher = currentTeacherId + " " + UiHelper.S(info["TEACHER_NAME"]);
                if (!teacherMap.ContainsKey(currentTeacher)) { teacherOptions.Add(currentTeacher); teacherMap[currentTeacher] = currentTeacherId; }
            }

            var v = UiHelper.Input("编辑开课 - " + UiHelper.S(info["COURSE_NAME"]) + "（" + offerId + "）\n当前状态：" + UiHelper.S(info["STATUS"]),
                DialogField.Combo("teacher", "授课教师", currentTeacher, teacherOptions, false),
                DialogField.Text("max", "容量", UiHelper.S(info["MAX_STUDENTS"])),
                DialogField.Text("room", "上课地点", UiHelper.S(info["CLASS_LOCATION"]), false));
            if (v == null) return;
            string teacherId;
            if (!teacherMap.TryGetValue(v["teacher"], out teacherId)) teacherId = "";
            int max;
            if (!int.TryParse((v["max"] ?? "").Trim(), out max) || max <= 0)
            { UiHelper.Error("容量必须是大于 0 的整数"); return; }
            Show(CourseService.UpdateOffer(offerId, teacherId, max, v["room"], UiHelper.I(info["ENROLLED"])));
        }

        private void OnApprove()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要审核的开课记录"); return; }
            string status = UiHelper.S(row["STATUS"]);
            if (status != "待开课") { UiHelper.Info("只有“待开课”的开课记录可以审核，当前状态为：" + status); return; }
            if (!UiHelper.Confirm("确定审核通过开课《" + UiHelper.S(row["COURSE_NAME"]) + "》吗？")) return;
            Show(CourseService.ApproveOffer(UiHelper.S(row["OFFER_ID"]), UiHelper.S(row["COURSE_NAME"])));
        }

        private void OnFinish()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要结课的开课记录"); return; }
            string status = UiHelper.S(row["STATUS"]);
            if (status == "已结课") { UiHelper.Info("该课程已经结课"); return; }
            if (status != "进行中") { UiHelper.Info("只有“进行中”的开课可以结课，当前状态为：" + status); return; }
            if (!UiHelper.Confirm("确定将《" + UiHelper.S(row["COURSE_NAME"]) + "》结课吗？\n结课后学生不能再选退课、教师不能再录入成绩。")) return;
            Show(CourseService.FinishOffer(UiHelper.S(row["OFFER_ID"])));
        }

        private void OnDelete()
        {
            var row = UiHelper.Selected(MainListView);
            if (row == null) { UiHelper.Info("请先选择要删除的开课记录"); return; }
            string id = UiHelper.S(row["OFFER_ID"]);
            string name = UiHelper.S(row["COURSE_NAME"]);
            if (!UiHelper.Confirm("确定删除开课《" + name + "》（" + id + "）吗？")) return;
            Show(CourseService.DeleteOffer(id, name));
        }

        private void Show(ServiceResult r)
        {
            if (r.Success) UiHelper.Info(r.Message); else UiHelper.Error(r.Message);
            Refresh();
        }
    }
}
