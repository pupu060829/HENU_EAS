using System;
using System.Collections.Generic;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>排课数据访问。</summary>
    public sealed class ScheduleRepository : RepositoryBase
    {
        public static List<Dictionary<string, object>> ListAll()
        {
            return Q(@"SELECT s.SCHEDULE_ID, o.COURSE_NAME, o.TEACHER_NAME, o.SEMESTER, s.WEEKDAY,
                              s.START_SECTION, s.END_SECTION, s.WEEKS, s.CLASSROOM
                       FROM course_schedule s JOIN course_offering o ON s.OFFER_ID=o.OFFER_ID
                       WHERE o.DELSTATUS='0' ORDER BY s.WEEKDAY, s.START_SECTION, o.COURSE_NAME");
        }

        public static Dictionary<string, object> Get(string id)
            => Q1("SELECT * FROM course_schedule WHERE SCHEDULE_ID=@id", P("@id", id));

        public static List<Dictionary<string, object>> ListForConflict(string semester)
            => Q(@"SELECT s.SCHEDULE_ID,s.WEEKDAY,s.START_SECTION,s.END_SECTION,s.WEEKS,s.CLASSROOM,
                          o.TEACHER_ID,o.TEACHER_NAME,o.COURSE_NAME,o.SEMESTER,s.OFFER_ID
                   FROM course_schedule s JOIN course_offering o ON s.OFFER_ID=o.OFFER_ID
                   WHERE o.DELSTATUS='0' AND (@sem='' OR o.SEMESTER=@sem)", P("@sem", semester));

        public static List<Dictionary<string, object>> GetOfferSchedule(string offerId)
            => Q("SELECT WEEKDAY,START_SECTION,END_SECTION,WEEKS FROM course_schedule WHERE OFFER_ID=@o", P("@o", offerId));

        public static void Insert(string id, string offerId, int weekday, int start, int end, string weeks, string room)
        {
            Exec(@"INSERT INTO course_schedule (SCHEDULE_ID,OFFER_ID,WEEKDAY,START_SECTION,END_SECTION,WEEKS,CLASSROOM)
                   VALUES(@id,@offer,@wd,@start,@end,@weeks,@room)",
                P("@id", id), P("@offer", offerId), P("@wd", weekday), P("@start", start),
                P("@end", end), P("@weeks", weeks), P("@room", string.IsNullOrEmpty(room) ? null : room));
        }

        public static void InsertAuto(string id, string offerId, int weekday, int start, int end, string room)
        {
            Exec(@"INSERT INTO course_schedule (SCHEDULE_ID,OFFER_ID,WEEKDAY,START_SECTION,END_SECTION,WEEKS,CLASSROOM)
                   VALUES(@id,@offer,@wd,@start,@end,'1-16',@room)",
                P("@id", id), P("@offer", offerId), P("@wd", weekday), P("@start", start),
                P("@end", end), P("@room", string.IsNullOrEmpty(room) ? null : room));
        }

        public static void FillClassLocation(string offerId, string room)
            => Exec("UPDATE course_offering SET CLASS_LOCATION=@room WHERE OFFER_ID=@id AND (CLASS_LOCATION IS NULL OR CLASS_LOCATION='')",
                P("@room", room), P("@id", offerId));

        public static int Update(string id, string offerId, int weekday, int start, int end, string weeks, string room)
            => Exec(@"UPDATE course_schedule SET OFFER_ID=@offer,WEEKDAY=@wd,START_SECTION=@start,END_SECTION=@end,
                             WEEKS=@weeks,CLASSROOM=@room WHERE SCHEDULE_ID=@id",
                P("@offer", offerId), P("@wd", weekday), P("@start", start), P("@end", end),
                P("@weeks", weeks), P("@room", string.IsNullOrEmpty(room) ? null : room), P("@id", id));

        public static int Delete(string id)
            => Exec("DELETE FROM course_schedule WHERE SCHEDULE_ID=@id", P("@id", id));

        // ---------------- 调课联动（事务内）----------------
        /// <summary>取该开课的全部排课记录。一门课可能一周排多次，调课时只能动其中的一条。</summary>
        public static List<Dictionary<string, object>> ListForAdjust(MySqlConnection c, MySqlTransaction t, string offerId)
            => Q(c, t, @"SELECT SCHEDULE_ID,WEEKDAY,START_SECTION,END_SECTION,WEEKS,CLASSROOM
                         FROM course_schedule WHERE OFFER_ID=@o
                         ORDER BY WEEKDAY,START_SECTION", P("@o", offerId));

        /// <summary>
        /// 写入或覆盖一条单次课例外。
        /// <para>同一节课（SCHEDULE_ID + 原上课日期）只保留一条，重复调整即覆盖，
        /// 由唯一键 uk_exc_slot 保证；返回值 1=新增，2=覆盖。</para>
        /// </summary>
        public static int UpsertException(MySqlConnection c, MySqlTransaction t, string id, string scheduleId,
            string offerId, string excType, DateTime originDate, int originWeekday, int originStart, int originEnd,
            DateTime? newDate, int newWeekday, int newStart, int newEnd, string newRoom, string appId, string note)
            => Exec(c, t, @"INSERT INTO schedule_exception
                              (EXCEPTION_ID,SCHEDULE_ID,OFFER_ID,EXC_TYPE,
                               ORIGIN_DATE,ORIGIN_WEEKDAY,ORIGIN_START,ORIGIN_END,
                               NEW_DATE,NEW_WEEKDAY,NEW_START,NEW_END,NEW_ROOM,APP_ID,NOTE,CREATE_TIME)
                            VALUES(@id,@sid,@o,@type,@od,@owd,@os,@oe,@nd,@nwd,@ns,@ne,@room,@app,@note,NOW())
                            ON DUPLICATE KEY UPDATE
                              EXC_TYPE=VALUES(EXC_TYPE), NEW_DATE=VALUES(NEW_DATE),
                              NEW_WEEKDAY=VALUES(NEW_WEEKDAY), NEW_START=VALUES(NEW_START),
                              NEW_END=VALUES(NEW_END), NEW_ROOM=VALUES(NEW_ROOM),
                              APP_ID=VALUES(APP_ID), NOTE=VALUES(NOTE), CREATE_TIME=NOW()",
                P("@id", id), P("@sid", scheduleId), P("@o", offerId), P("@type", excType),
                P("@od", originDate), P("@owd", originWeekday), P("@os", originStart), P("@oe", originEnd),
                P("@nd", newDate.HasValue ? (object)newDate.Value : null), P("@nwd", newWeekday),
                P("@ns", newStart), P("@ne", newEnd),
                P("@room", string.IsNullOrEmpty(newRoom) ? null : newRoom),
                P("@app", string.IsNullOrEmpty(appId) ? null : appId),
                P("@note", string.IsNullOrEmpty(note) ? null : note));

        /// <summary>
        /// 该日期该时段已存在的单次例外（用于检测“调到的时段已被别人占”）。
        /// <para>固定排课冲突由 AcademicRules 按星期+周次判定；单次例外只存在于某一天，
        /// 必须按具体日期比对，两者互补。</para>
        /// </summary>
        public static List<Dictionary<string, object>> ListExceptionConflicts(MySqlConnection c, MySqlTransaction t,
            DateTime newDate, int start, int end, string excludeScheduleId)
            => Q(c, t, @"SELECT e.EXCEPTION_ID, e.SCHEDULE_ID, e.NEW_START, e.NEW_END, e.NEW_ROOM,
                                o.COURSE_NAME, o.TEACHER_ID, o.TEACHER_NAME
                         FROM schedule_exception e JOIN course_offering o ON e.OFFER_ID=o.OFFER_ID
                         WHERE e.NEW_DATE=@d AND e.EXC_TYPE='调课'
                           AND NOT (e.NEW_END < @s OR e.NEW_START > @e)
                           AND (@excl='' OR e.SCHEDULE_ID<>@excl)",
                P("@d", newDate), P("@s", start), P("@e", end),
                P("@excl", excludeScheduleId ?? ""));

        /// <summary>某开课的全部单次例外（供课表/审批结果展示）。</summary>
        public static List<Dictionary<string, object>> ListExceptions(string offerId)
            => Q(@"SELECT e.EXCEPTION_ID, e.SCHEDULE_ID, e.EXC_TYPE,
                         DATE_FORMAT(e.ORIGIN_DATE,'%Y-%m-%d') AS ORIGIN_DATE,
                         DATE_FORMAT(e.NEW_DATE,'%Y-%m-%d') AS NEW_DATE,
                         e.NEW_WEEKDAY, e.NEW_START, e.NEW_END, e.NEW_ROOM, e.NOTE, e.CREATE_TIME
                  FROM schedule_exception e WHERE e.OFFER_ID=@o
                  ORDER BY e.ORIGIN_DATE DESC", P("@o", offerId));

        /// <summary>把单条排课记录迁移到新的星期与节次（整条调课生效）。</summary>
        public static int RescheduleOne(MySqlConnection c, MySqlTransaction t, string scheduleId, int weekday,
            int startSection, int endSection)
            => Exec(c, t, @"UPDATE course_schedule SET WEEKDAY=@wd, START_SECTION=@ss, END_SECTION=@es
                            WHERE SCHEDULE_ID=@id",
                P("@wd", weekday), P("@ss", startSection), P("@es", endSection), P("@id", scheduleId));

        // ---------------- 学生 / 教师课表 ----------------
        /// <summary>单次调整说明：把该排课下的例外拼成一句话，如“11-20 调至 11-22 第5-6节”。</summary>
        private const string ExceptionTextSql =
            @"(SELECT GROUP_CONCAT(CASE WHEN e.EXC_TYPE='停课'
                                       THEN CONCAT(DATE_FORMAT(e.ORIGIN_DATE,'%m-%d'),' 停课')
                                       ELSE CONCAT(DATE_FORMAT(e.ORIGIN_DATE,'%m-%d'),' 调至 ',
                                                   DATE_FORMAT(e.NEW_DATE,'%m-%d'),
                                                   ' 第',e.NEW_START,'-',e.NEW_END,'节')
                                  END SEPARATOR '；')
                FROM schedule_exception e WHERE e.SCHEDULE_ID=s.SCHEDULE_ID) AS EXCEPTION_TEXT";

        public static List<Dictionary<string, object>> ListForStudent(string studentNo)
            => Q(@"SELECT s.SCHEDULE_ID, s.WEEKDAY, s.START_SECTION, s.END_SECTION, s.WEEKS,
                          o.COURSE_NAME,
                          IFNULL(s.CLASSROOM, o.CLASS_LOCATION) AS CLASSROOM, " + ExceptionTextSql + @"
                   FROM student_selection x
                   JOIN course_offering o ON x.OFFER_ID=o.OFFER_ID AND o.DELSTATUS='0'
                   JOIN course_schedule s ON s.OFFER_ID=o.OFFER_ID
                   WHERE x.STUDENT_NO=@s AND x.STATUS='已选' ORDER BY s.WEEKDAY, s.START_SECTION", P("@s", studentNo));

        public static List<Dictionary<string, object>> ListForTeacher(string teacherId)
            => Q(@"SELECT o.OFFER_ID, o.COURSE_ID, o.COURSE_NAME, o.SEMESTER,
                          IFNULL(cp.TOTAL_HOURS,0) AS TOTAL_HOURS,
                          s.SCHEDULE_ID, s.WEEKDAY, s.START_SECTION, s.END_SECTION, s.WEEKS,
                          IFNULL(s.CLASSROOM, o.CLASS_LOCATION) AS CLASSROOM, " + ExceptionTextSql + @"
                   FROM course_offering o JOIN course_schedule s ON s.OFFER_ID=o.OFFER_ID
                   LEFT JOIN course_pool cp ON cp.COURSE_ID=o.COURSE_ID
                   WHERE o.TEACHER_ID=@t AND o.DELSTATUS='0' ORDER BY s.WEEKDAY, s.START_SECTION", P("@t", teacherId));
    }
}
