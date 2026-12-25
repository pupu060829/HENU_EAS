using System.Collections.Generic;
using EAS.DAL.Repositories;
using EAS.DAL.State;

namespace EAS.BLL.Services
{
    /// <summary>课程与开课业务服务：课程库维护、开课状态流转、排课选项数据。</summary>
    public static class CourseService
    {
        public static List<Dictionary<string, object>> ListPool(string keyword)
        {
            AccessControl.ThrowIfNot("查看课程库", AccessControl.Admin, AccessControl.Teacher);
            return CourseRepository.ListPool(keyword);
        }

        public static Dictionary<string, object> GetPool(string id)
        {
            AccessControl.ThrowIfNot("查看课程库", AccessControl.Admin, AccessControl.Teacher);
            return CourseRepository.GetPoolById(id);
        }

        public static ServiceResult AddCourse(string id, string name, string type, decimal credit,
            int total, int theory, int practice, string textbook)
        {
            ServiceResult deny = AccessControl.Require("新增课程", AccessControl.Admin);
            if (deny != null) return deny;

            if (id.Length > 16) return ServiceResult.Fail("课程号长度不能超过 16 个字符");
            if (CourseRepository.CountPoolById(id) > 0) return ServiceResult.Fail("课程号 " + id + " 已存在，请更换课程号");
            CourseRepository.InsertPool(id, name, type, credit, total, theory, practice, textbook);
            SystemRepository.Log("新增课程", "课程号 " + id + "，名称 " + name);
            return ServiceResult.Ok("课程新增成功");
        }

        public static ServiceResult UpdateCourse(string id, string name, string type, decimal credit,
            int total, int theory, int practice, string textbook)
        {
            ServiceResult deny = AccessControl.Require("编辑课程", AccessControl.Admin);
            if (deny != null) return deny;

            CourseRepository.UpdatePool(id, name, type, credit, total, theory, practice, textbook);
            SystemRepository.Log("编辑课程", "课程号 " + id + "，名称 " + name);
            return ServiceResult.Ok("课程信息已保存");
        }

        public static ServiceResult DeleteCourse(string id, string name)
        {
            ServiceResult deny = AccessControl.Require("删除课程", AccessControl.Admin);
            if (deny != null) return deny;

            int used = CourseRepository.CountPoolRefs(id);
            if (used > 0) return ServiceResult.Fail("课程《" + name + "》已被 " + used + " 条开课记录引用，不能删除");
            CourseRepository.LogicalDeletePool(id);
            SystemRepository.Log("删除课程", "课程号 " + id + "，名称 " + name);
            return ServiceResult.Ok("课程已删除");
        }

        // ---------------- 开课 ----------------
        public static List<Dictionary<string, object>> ListOffers()
        {
            AccessControl.ThrowIfNot("查看开课管理", AccessControl.Admin, AccessControl.Teacher);
            return CourseRepository.ListOffers();
        }

        /// <summary>某教师本人的全部开课记录（供调停课申请选课使用）。</summary>
        public static List<Dictionary<string, object>> ListOffersByTeacher(string teacherId)
        {
            AccessControl.ThrowIfNotSelf("查看本人授课课程", teacherId, AccessControl.Admin);
            return CourseRepository.ListOffersByTeacherFull(teacherId);
        }

        public static List<Dictionary<string, object>> ListPoolOptions()
        {
            AccessControl.ThrowIfNot("查看课程库选项", AccessControl.Admin, AccessControl.Teacher);
            return CourseRepository.ListPoolOptions();
        }

        public static List<Dictionary<string, object>> ListTeacherOptions()
        {
            AccessControl.ThrowIfNot("查看教师选项", AccessControl.Admin);
            return TeacherRepository.ListOptions();
        }

        public static Dictionary<string, object> GetOffer(string id)
        {
            AccessControl.ThrowIfNot("查看开课信息", AccessControl.Admin, AccessControl.Teacher);
            return CourseRepository.GetOffer(id);
        }

        public static ServiceResult AddOffer(string courseId, string teacherId, string semester, int max, string room)
        {
            ServiceResult deny = AccessControl.Require("新增开课", AccessControl.Admin);
            if (deny != null) return deny;

            if (string.IsNullOrEmpty(courseId)) return ServiceResult.Fail("请选择课程");
            if (semester.Length == 0) return ServiceResult.Fail("请填写学期");
            if (max <= 0) return ServiceResult.Fail("容量必须是大于 0 的整数");

            var course = CourseRepository.GetPoolBrief(courseId);
            if (course == null) return ServiceResult.Fail("所选课程不存在，请刷新后重试");
            if (CourseRepository.CountOfferDuplicate(courseId, semester) > 0)
                return ServiceResult.Fail("课程 " + courseId + " 在 " + semester + " 学期已开课，不能重复开课");

            string teacherName = "";
            if (!string.IsNullOrEmpty(teacherId))
            {
                var t = TeacherRepository.GetName(teacherId);
                teacherName = t == null ? "" : EAS.DAL.ValueHelper.S(t["TEACHER_NAME"]);
            }

            string courseName = EAS.DAL.ValueHelper.S(course["COURSE_NAME"]);
            decimal credit = EAS.DAL.ValueHelper.Dec(course["CREDIT"]);
            CourseRepository.InsertOffer(AppState.NewLongId(), courseId, courseName, semester, teacherId,
                teacherName, max, credit, room, "待开课");
            SystemRepository.Log("新增开课", "课程 " + courseId + "《" + courseName + "》学期 " + semester);
            return ServiceResult.Ok("开课记录已创建");
        }

        public static ServiceResult UpdateOffer(string id, string teacherId, int max, string room, int enrolled)
        {
            ServiceResult deny = AccessControl.Require("编辑开课", AccessControl.Admin);
            if (deny != null) return deny;

            if (max <= 0) return ServiceResult.Fail("容量必须是大于 0 的整数");
            if (max < enrolled) return ServiceResult.Fail("容量（" + max + "）不能小于已选人数（" + enrolled + "）。");

            string teacherName = "";
            if (!string.IsNullOrEmpty(teacherId))
            {
                var t = TeacherRepository.GetName(teacherId);
                teacherName = t == null ? "" : EAS.DAL.ValueHelper.S(t["TEACHER_NAME"]);
            }
            CourseRepository.UpdateOffer(id, teacherId, teacherName, max, room);
            SystemRepository.Log("编辑开课", id, "开课编号 " + id + "，容量 " + max + "，教室 " + room);
            return ServiceResult.Ok("开课信息已保存");
        }

        public static ServiceResult ApproveOffer(string id, string courseName)
        {
            ServiceResult deny = AccessControl.Require("审核开课", AccessControl.Admin);
            if (deny != null) return deny;

            int moved = CourseRepository.TransitionStatus(id, "待开课", "进行中");
            if (moved == 0) return ServiceResult.Fail("该开课状态已变化，请刷新后重试。");

            var offer = CourseRepository.GetOffer(id);
            if (offer != null)
            {
                string teacherId = EAS.DAL.ValueHelper.S(offer["TEACHER_ID"]);
                if (!string.IsNullOrEmpty(teacherId))
                {
                    SystemRepository.Notify(teacherId, "开课审核通过",
                        "您讲授的《" + EAS.DAL.ValueHelper.S(offer["COURSE_NAME"]) + "》（" +
                        EAS.DAL.ValueHelper.S(offer["SEMESTER"]) + "）开课审核通过。", "教学");
                }
            }
            SystemRepository.Log("审核开课", "开课编号 " + id + " 审核通过，状态改为进行中");
            return ServiceResult.Ok("审核通过，开课状态已改为“进行中”");
        }

        public static ServiceResult FinishOffer(string id)
        {
            ServiceResult deny = AccessControl.Require("课程结课", AccessControl.Admin);
            if (deny != null) return deny;

            int closed = CourseRepository.TransitionStatus(id, "进行中", "已结课");
            if (closed == 0) return ServiceResult.Fail("该开课状态已变化，请刷新后重试。");
            SystemRepository.Log("结课", id, "开课编号 " + id + " 结课");
            return ServiceResult.Ok("课程已结课");
        }

        public static ServiceResult DeleteOffer(string id, string courseName)
        {
            ServiceResult deny = AccessControl.Require("删除开课", AccessControl.Admin);
            if (deny != null) return deny;

            int schedules = CourseRepository.CountSchedules(id);
            int selections = CourseRepository.CountSelections(id);
            if (schedules > 0 || selections > 0)
                return ServiceResult.Fail("《" + courseName + "》已有 " + schedules + " 条排课、" + selections + " 条选课记录，不能删除");
            CourseRepository.LogicalDeleteOffer(id);
            SystemRepository.Log("删除开课", "开课编号 " + id + "，课程 " + courseName);
            return ServiceResult.Ok("开课记录已删除");
        }

        public static List<Dictionary<string, object>> ListCoursesForStudent(string studentNo, string keyword)
        {
            AccessControl.ThrowIfNotSelf("查看本人课程", studentNo, AccessControl.Admin);
            return DAL.Repositories.SelectionRepository.ListMyCourses(studentNo, keyword);
        }

        public static Dictionary<string, object> GetCourseDetailForStudent(string courseId)
        {
            AccessControl.ThrowIfNot("查看课程详情", AccessControl.Admin, AccessControl.Teacher, AccessControl.Student);
            return DAL.Repositories.SelectionRepository.GetCourseDetail(courseId);
        }
    }
}
