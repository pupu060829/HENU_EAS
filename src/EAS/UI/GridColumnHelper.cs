using System.Collections.Generic;

namespace EAS.UI
{
    /// <summary>
    /// 列表表头：把数据库字段名翻译成中文，找不到时原样显示
    /// </summary>
    public static class GridColumnHelper
    {
        private static readonly Dictionary<string, string> Map = Build();

        private static Dictionary<string, string> Build()
        {
            var d = new Dictionary<string, string>();
            // 用 Put 写入：即使以后不小心写重复键，也不会让整个类崩溃
            void Put(string key, string value)
            {
                if (!d.ContainsKey(key)) d[key] = value;
            }

            // 通用
            Put("ID", "主键ID");
            Put("STATUS", "状态");
            Put("CREATE_TIME", "创建时间");
            Put("DELSTATUS", "删除标记");
            Put("ROLE", "角色");
            Put("USER_ID", "操作人账号");
            Put("USER_NAME", "操作人");
            Put("ACTION", "操作");
            Put("DETAIL", "操作详情");
            Put("LOG_ID", "日志编号");
            Put("MSG_ID", "消息编号");
            Put("TARGET_USER_ID", "接收人");
            Put("MSG_TYPE", "消息类型");
            Put("IS_READ", "是否已读");
            Put("CONFIG_KEY", "配置项");
            Put("CONFIG_VALUE", "配置值");
            Put("NOTE", "说明");

            // 学生 / 教师
            Put("STUDENT_NO", "学号");
            Put("STUDENT_NAME", "姓名");
            Put("SEX", "性别");
            Put("MAJOR_NAME", "专业");
            Put("MAJORNUM", "专业代码");
            Put("SYSTEM_NAME", "系部");
            Put("GRADE", "年级");
            Put("CLASS_NAME", "班级");
            Put("STUDENT_LEVEL", "层次");
            Put("POLITICS", "政治面貌");
            Put("NATION", "民族");
            Put("BIRTHDAY", "出生日期");
            Put("ID_CARD", "身份证号");
            Put("PHONE", "电话");
            Put("EMAIL", "邮箱");
            Put("ADDRESS", "家庭住址");
            Put("ENROLLMENT_DATE", "入学日期");
            Put("TEACHER_ID", "教师编号");
            Put("TEACHER_NAME", "教师姓名");
            Put("TEACHER_SEX", "性别");
            Put("TITLE_CN", "职称");
            Put("DEPARTMENT", "所属系部");
            Put("TEACHER_NOTE", "备注");

            // 院系 / 专业
            Put("DEPARTMENT_INDEX", "院部编号");
            Put("DEPARTMENT_NAME", "院部名称");
            Put("DEPARTMENT_NOTE", "院部简介");
            Put("SYSTEM_INDEX", "系部编号");
            Put("BELONG_DEPARTMENT", "所属院部");
            Put("BELONG_SYSTEM", "所属系部");
            Put("MAJOR_INDEX", "专业编号");
            Put("MAJOR_NUMBER", "专业代码");
            Put("MAJOR_LEVEL", "培养层次");
            Put("MAJOR_NOTE", "备注");

            // 课程
            Put("COURSE_ID", "课程号");
            Put("COURSE_NAME", "课程名称");
            Put("COURSE_TYPE", "课程类型");
            Put("CREDIT", "学分");
            Put("TOTAL_HOURS", "总学时");
            Put("THEORY_HOURS", "理论学时");
            Put("PRACTICE_HOURS", "实践学时");
            Put("TEXTBOOK", "教材");

            // 开课 / 排课 / 选课
            Put("OFFER_ID", "开课编号");
            Put("SEMESTER", "学期");
            Put("MAX_STUDENTS", "容量");
            Put("ENROLLED", "已选人数");
            Put("CLASS_LOCATION", "上课地点");
            Put("SCHEDULE_ID", "排课编号");
            Put("WEEKDAY", "星期");
            Put("START_SECTION", "开始节次");
            Put("END_SECTION", "结束节次");
            Put("WEEKS", "上课周次");
            Put("CLASSROOM", "教室");
            Put("SELECT_ID", "选课编号");
            Put("SELECT_TIME", "选课时间");

            // 成绩
            Put("SCORE_INDEX", "成绩编号");
            Put("DAILY_SCORE", "平时成绩");
            Put("MID_SCORE", "期中成绩");
            Put("LAST_SCORE", "期末成绩");
            Put("TOTAL_SCORE", "总评成绩");
            Put("CREDIT_SCORE", "获得学分");
            Put("GPA_POINT", "绩点");
            Put("IS_PASSED", "是否通过");
            Put("IS_PUBLISHED", "是否发布");
            Put("IS_LOCKED", "是否锁定");
            Put("INPUT_BY", "录入教师");
            Put("INPUT_TIME", "录入时间");

            // 考试
            Put("EXAM_ID", "考试编号");
            Put("EXAM_TYPE", "考试类型");
            Put("EXAM_DATE", "考试日期");
            Put("EXAM_NOTE", "说明");
            Put("START_TIME", "开始时间");
            Put("END_TIME", "结束时间");
            Put("INVIGILATOR_ID", "监考教师编号");
            Put("INVIGILATOR_NAME", "监考教师");

            // 申请
            Put("APP_ID", "申请编号");
            Put("APPLICANT_ID", "申请人编号");
            Put("APPLICANT_NAME", "申请人");
            Put("APPLICANT_ROLE", "申请人身份");
            Put("APP_TYPE", "申请类型");
            Put("REASON", "申请理由");
            Put("ATTACHMENT", "附件");
            Put("APP_STATUS", "审批状态");
            Put("APPROVER_ID", "审批人编号");
            Put("APPROVER_NAME", "审批人");
            Put("APPROVE_NOTE", "审批意见");
            Put("APPROVE_TIME", "审批时间");

            // 通知
            Put("NOTICE_ID", "公告编号");
            Put("TITLE", "标题");
            Put("CONTENT", "内容");
            Put("NOTICE_TYPE", "类型");
            Put("TARGET_ROLE", "接收对象");
            Put("PUBLISH_BY", "发布人编号");
            Put("PUBLISH_NAME", "发布人");
            Put("IS_TOP", "是否置顶");

            // 其他
            Put("REWARD_INDEX", "奖惩编号");
            Put("DATE", "日期");
            Put("TYPE", "类型");
            Put("REWARD_NOTE", "奖惩说明");

            return d;
        }

        public static string Get(string column)
        {
            if (string.IsNullOrEmpty(column)) return column;
            return Map.TryGetValue(column.ToUpper(), out var v) ? v : column;
        }
    }
}
