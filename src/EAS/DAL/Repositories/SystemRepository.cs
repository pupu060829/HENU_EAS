using System;
using System.Collections.Generic;
using EAS.DAL.State;
using EAS.DAL;
using MySqlConnector;

namespace EAS.DAL.Repositories
{
    /// <summary>系统级数据访问：配置、结构升级、操作日志、消息。</summary>
    public sealed class SystemRepository : RepositoryBase
    {
        // ---------------- 配置 ----------------
        public static string Config(string key, string def = "")
        {
            try
            {
                var row = Q1("SELECT CONFIG_VALUE FROM system_config WHERE CONFIG_KEY=@k", P("@k", key));
                return row == null ? def : ValueHelper.S(row["CONFIG_VALUE"]);
            }
            catch { return def; }
        }

        public static void SetConfig(string key, string value)
        {
            Exec(@"INSERT INTO system_config (CONFIG_KEY,CONFIG_VALUE) VALUES(@k,@v)
                   ON DUPLICATE KEY UPDATE CONFIG_VALUE=@v", P("@k", key), P("@v", value));
        }

        public static bool SelectionOpen() => Config("SELECTION_OPEN", "1") == "1";
        public static string CurrentSemester() => Config("CURRENT_SEMESTER", "2024-2025-1");

        // ---------------- 结构升级 ----------------
        public static void EnsureSchema()
        {
            try
            {
                Exec(@"CREATE TABLE IF NOT EXISTS `operation_log` (
                        `LOG_ID` VARCHAR(32) NOT NULL, `USER_ID` VARCHAR(32) NULL,
                        `USER_NAME` VARCHAR(32) NULL, `ROLE` VARCHAR(16) NULL,
                        `ACTION` VARCHAR(64) NOT NULL, `DETAIL` VARCHAR(500) NULL,
                        `CREATE_TIME` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        PRIMARY KEY (`LOG_ID`), KEY `idx_log_user` (`USER_ID`), KEY `idx_log_time` (`CREATE_TIME`)
                      ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
                Exec(@"CREATE TABLE IF NOT EXISTS `message_info` (
                        `MSG_ID` VARCHAR(32) NOT NULL, `TARGET_USER_ID` VARCHAR(32) NOT NULL,
                        `TITLE` VARCHAR(128) NOT NULL, `CONTENT` VARCHAR(500) NOT NULL,
                        `MSG_TYPE` VARCHAR(16) NOT NULL DEFAULT '系统', `IS_READ` TINYINT(1) NOT NULL DEFAULT 0,
                        `CREATE_TIME` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        PRIMARY KEY (`MSG_ID`), KEY `idx_msg_target` (`TARGET_USER_ID`), KEY `idx_msg_read` (`IS_READ`)
                      ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
                Exec(@"CREATE TABLE IF NOT EXISTS `system_config` (
                        `CONFIG_KEY` VARCHAR(32) NOT NULL, `CONFIG_VALUE` VARCHAR(128) NULL, `NOTE` VARCHAR(255) NULL,
                        PRIMARY KEY (`CONFIG_KEY`)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4");
                Exec(@"INSERT IGNORE INTO `system_config` (`CONFIG_KEY`,`CONFIG_VALUE`,`NOTE`) VALUES
                       ('SELECTION_OPEN','1','选课开关：1=开放，0=关闭'),('CURRENT_SEMESTER','2024-2025-1','当前学期')");

                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='score_info' AND COLUMN_NAME='IS_LOCKED'") == 0)
                    Exec("ALTER TABLE `score_info` ADD COLUMN `IS_LOCKED` TINYINT(1) NOT NULL DEFAULT 0 COMMENT '1=教师已提交锁定'");

                // 缓考 / 补考是“个人考试”，必须在考试安排上标注学号；
                // NULL 表示整门课统一安排的期末考试（老数据全部为 NULL，语义不变）。
                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='exam_arrangement' AND COLUMN_NAME='STUDENT_NO'") == 0)
                {
                    Exec("ALTER TABLE `exam_arrangement` ADD COLUMN `STUDENT_NO` VARCHAR(16) NULL " +
                         "COMMENT '个人考试（缓考/补考）所属学号；NULL=整门课统一安排' AFTER `EXAM_TYPE`");
                    Exec("ALTER TABLE `exam_arrangement` ADD KEY `idx_exam_student` (`OFFER_ID`,`STUDENT_NO`)");
                }
                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='operation_log' AND COLUMN_NAME='TARGET'") == 0)
                    Exec("ALTER TABLE `operation_log` ADD COLUMN `TARGET` VARCHAR(64) NULL COMMENT '操作对象' AFTER `ACTION`");

                // 缓考按人唯一：同一开课、同一学生、同一考试类型只能有一条。
                // 审批里“先查 GetDefer 再插”在并发下两端都会通过检查（没有行可锁），
                // 唯一键才是最后一道闸；建键前先清历史重复（同一人同一课保留日期最新的一条）。
                if (Count(@"SELECT COUNT(*) FROM information_schema.STATISTICS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='exam_arrangement'
                              AND INDEX_NAME='uk_exam_person'") == 0)
                {
                    Exec(@"DELETE e FROM `exam_arrangement` e
                           JOIN `exam_arrangement` k
                             ON e.OFFER_ID=k.OFFER_ID AND e.STUDENT_NO=k.STUDENT_NO
                            AND e.EXAM_TYPE=k.EXAM_TYPE
                          WHERE e.STUDENT_NO IS NOT NULL
                            AND (e.EXAM_DATE < k.EXAM_DATE
                                 OR (e.EXAM_DATE = k.EXAM_DATE AND e.EXAM_ID < k.EXAM_ID))");
                    Exec("ALTER TABLE `exam_arrangement` ADD UNIQUE KEY `uk_exam_person` " +
                         "(`OFFER_ID`,`STUDENT_NO`,`EXAM_TYPE`)");
                }

                // 登录失败锁定：计数与到期时间都必须落在账号行上，否则并发爆破时日志里全是记录、
                // 却没有任何一处参与判定，等于没有限制。
                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='user_account' AND COLUMN_NAME='FAIL_COUNT'") == 0)
                    Exec("ALTER TABLE `user_account` ADD COLUMN `FAIL_COUNT` INT NOT NULL DEFAULT 0 " +
                         "COMMENT '连续登录失败次数（登录成功后清零）'");
                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='user_account' AND COLUMN_NAME='LOCK_UNTIL'") == 0)
                    Exec("ALTER TABLE `user_account` ADD COLUMN `LOCK_UNTIL` DATETIME NULL " +
                         "COMMENT '锁定截止时间；NULL 或早于当前时间表示未锁定'");

                // 成绩表补业务唯一键：一个学生在一门开课下只能有一条成绩。
                // 建键前先清理历史重复（同一键保留输入时间最新的一条），否则 ALTER 会直接失败。
                if (Count(@"SELECT COUNT(*) FROM information_schema.STATISTICS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='score_info'
                              AND INDEX_NAME='uk_stu_offer_score'") == 0)
                {
                    Exec(@"DELETE s FROM `score_info` s
                           JOIN `score_info` k
                             ON s.STUDENT_NO=k.STUDENT_NO AND s.OFFER_ID=k.OFFER_ID
                          WHERE s.OFFER_ID IS NOT NULL
                            AND (IFNULL(s.INPUT_TIME,'1970-01-01') < IFNULL(k.INPUT_TIME,'1970-01-01')
                                 OR (IFNULL(s.INPUT_TIME,'1970-01-01') = IFNULL(k.INPUT_TIME,'1970-01-01')
                                     AND s.SCORE_INDEX < k.SCORE_INDEX))");
                    Exec("ALTER TABLE `score_info` ADD UNIQUE KEY `uk_stu_offer_score` (`STUDENT_NO`,`OFFER_ID`)");
                }

                // 单次课调整：固定时段留在 course_schedule，例外单独记账。
                Exec(@"CREATE TABLE IF NOT EXISTS `schedule_exception` (
                        `EXCEPTION_ID` VARCHAR(32) NOT NULL, `SCHEDULE_ID` VARCHAR(32) NOT NULL,
                        `OFFER_ID` VARCHAR(32) NOT NULL,
                        `EXC_TYPE` VARCHAR(16) NOT NULL DEFAULT '调课',
                        `ORIGIN_DATE` DATE NOT NULL, `ORIGIN_WEEKDAY` TINYINT NULL,
                        `ORIGIN_START` TINYINT NULL, `ORIGIN_END` TINYINT NULL,
                        `NEW_DATE` DATE NULL, `NEW_WEEKDAY` TINYINT NULL,
                        `NEW_START` TINYINT NULL, `NEW_END` TINYINT NULL,
                        `NEW_ROOM` VARCHAR(64) NULL, `APP_ID` VARCHAR(32) NULL, `NOTE` VARCHAR(255) NULL,
                        `CREATE_TIME` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        PRIMARY KEY (`EXCEPTION_ID`),
                        UNIQUE KEY `uk_exc_slot` (`SCHEDULE_ID`,`ORIGIN_DATE`),
                        KEY `idx_exc_offer` (`OFFER_ID`), KEY `idx_exc_newdate` (`NEW_DATE`)
                      ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='单次课调整（调课/停课例外）'");

                // 免修独立成表（见 TESTDB 注释）。
                Exec(@"CREATE TABLE IF NOT EXISTS `exemption_info` (
                        `EXEMPT_ID` VARCHAR(32) NOT NULL, `STUDENT_NO` VARCHAR(16) NOT NULL,
                        `COURSE_ID` VARCHAR(16) NOT NULL, `COURSE_NAME` VARCHAR(64) NULL,
                        `OFFER_ID` VARCHAR(32) NULL, `CREDIT` DECIMAL(3,1) NOT NULL DEFAULT 0,
                        `APP_ID` VARCHAR(32) NULL, `APPROVER_ID` VARCHAR(32) NULL,
                        `APPROVER_NAME` VARCHAR(32) NULL,
                        `EXEMPT_TIME` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        `NOTE` VARCHAR(255) NULL,
                        PRIMARY KEY (`EXEMPT_ID`),
                        UNIQUE KEY `uk_exempt_stu_course` (`STUDENT_NO`,`COURSE_ID`),
                        KEY `idx_exempt_student` (`STUDENT_NO`)
                      ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='免修记录（独立于成绩）'");

                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='application_info'
                              AND COLUMN_NAME='ADJUST_SCOPE'") == 0)
                    Exec("ALTER TABLE `application_info` ADD COLUMN `ADJUST_SCOPE` VARCHAR(16) NULL " +
                         "COMMENT '调课范围：整条排课 / 单次课（仅调课用）' AFTER `NEW_TIME`");

                // 历史上写在 score_info 里的免修行（无总评、无绩点、记为通过、有学分）迁到 exemption_info。
                // 只跑一次：否则将来任何“无总评的通过记录”都会被反复搬走。
                if (Config("EXEMPT_MIGRATED") != "1")
                {
                    const string legacyExempt = @"TOTAL_SCORE IS NULL AND GPA_POINT IS NULL
                                                  AND IFNULL(IS_PASSED,0)=1 AND CREDIT_SCORE IS NOT NULL";
                    int moved = Exec(@"INSERT IGNORE INTO `exemption_info`
                                        (EXEMPT_ID,STUDENT_NO,COURSE_ID,COURSE_NAME,OFFER_ID,CREDIT,
                                         APPROVER_ID,EXEMPT_TIME,NOTE)
                                       SELECT REPLACE(UUID(),'-',''), STUDENT_NO, COURSE_ID, COURSE_NAME, OFFER_ID,
                                              IFNULL(CREDIT_SCORE,0), INPUT_BY, IFNULL(INPUT_TIME,NOW()),
                                              '由 score_info 自动迁移'
                                       FROM `score_info` WHERE " + legacyExempt);
                    if (moved > 0)
                    {
                        Exec("DELETE FROM `score_info` WHERE " + legacyExempt);
                        Log("结构升级", "免修迁移",
                            "已将 " + moved + " 条写在成绩表里的免修记录迁移到 exemption_info");
                    }
                    SetConfig("EXEMPT_MIGRATED", "1");
                }

                int pwdLen = Count(@"SELECT IFNULL(MAX(CHARACTER_MAXIMUM_LENGTH),0) FROM information_schema.COLUMNS
                                     WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='user_account' AND COLUMN_NAME='password'");
                if (pwdLen > 0 && pwdLen < 128)
                    Exec("ALTER TABLE `user_account` MODIFY COLUMN `password` VARCHAR(255) NOT NULL COMMENT '密码哈希'");
                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='application_info' AND COLUMN_NAME='ORIGIN_TIME'") == 0)
                    Exec("ALTER TABLE `application_info` ADD COLUMN `ORIGIN_TIME` DATETIME NULL AFTER `COURSE_NAME`");
                if (Count(@"SELECT COUNT(*) FROM information_schema.COLUMNS
                            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME='application_info' AND COLUMN_NAME='NEW_TIME'") == 0)
                    Exec("ALTER TABLE `application_info` ADD COLUMN `NEW_TIME` DATETIME NULL AFTER `ORIGIN_TIME`");
                Exec(@"CREATE TABLE IF NOT EXISTS `student_status_change` (
                        `CHANGE_ID` VARCHAR(32) NOT NULL, `STUDENT_NO` VARCHAR(16) NOT NULL,
                        `OLD_STATUS` VARCHAR(16) NULL, `NEW_STATUS` VARCHAR(16) NULL,
                        `CHANGE_TYPE` VARCHAR(16) NULL, `CHANGE_NOTE` VARCHAR(255) NULL,
                        `OPERATOR_ID` VARCHAR(32) NULL, `OPERATOR_NAME` VARCHAR(32) NULL,
                        `CHANGE_TIME` DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
                        PRIMARY KEY (`CHANGE_ID`), KEY `idx_change_stu` (`STUDENT_NO`)
                      ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='学籍变动历史'");
            }
            catch (Exception ex)
            {
                // 结构升级失败不再静默吞掉：缺列会让后续业务写入直接报错，
                // 这里至少留下痕迹，便于排查“为什么某个功能突然不可用”。
                WriteLogFallback("结构升级", "EnsureSchema", "自动建表/补列失败：" + ex.Message, ex);
            }
        }

        // ---------------- 操作日志 ----------------
        public static void Log(string action, string detail) => Log(action, "", detail);

        public static void Log(string action, string target, string detail)
        {
            try
            {
                var u = AppState.CurrentLoginUser;
                Exec("INSERT INTO operation_log (LOG_ID,USER_ID,USER_NAME,ROLE,ACTION,TARGET,DETAIL) VALUES(@id,@uid,@un,@role,@act,@tg,@det)",
                    P("@id", AppState.NewLongId()), P("@uid", u == null ? "" : u.UserId),
                    P("@un", u == null ? "" : u.RealName), P("@role", u == null ? "" : u.Role),
                    P("@act", action ?? ""), P("@tg", Cut(target, 60)), P("@det", Cut(detail, 480)));
            }
            catch
            {
                try
                {
                    var u = AppState.CurrentLoginUser;
                    Exec("INSERT INTO operation_log (LOG_ID,USER_ID,USER_NAME,ROLE,ACTION,DETAIL) VALUES(@id,@uid,@un,@role,@act,@det)",
                        P("@id", AppState.NewLongId()), P("@uid", u == null ? "" : u.UserId),
                        P("@un", u == null ? "" : u.RealName), P("@role", u == null ? "" : u.Role),
                        P("@act", action ?? ""),
                        P("@det", Cut((string.IsNullOrEmpty(target) ? "" : "对象：" + target + "；") + detail, 480)));
                }
                catch (Exception ex) { WriteLogFallback(action, target, detail, ex); }
            }
        }

        public static void Log(MySqlConnection c, MySqlTransaction t, string action, string target, string detail)
        {
            var u = AppState.CurrentLoginUser;
            Exec(c, t, "INSERT INTO operation_log (LOG_ID,USER_ID,USER_NAME,ROLE,ACTION,TARGET,DETAIL) VALUES(@id,@uid,@un,@role,@act,@tg,@det)",
                P("@id", AppState.NewLongId()), P("@uid", u == null ? "" : u.UserId),
                P("@un", u == null ? "" : u.RealName), P("@role", u == null ? "" : u.Role),
                P("@act", action ?? ""), P("@tg", Cut(target, 60)), P("@det", Cut(detail, 480)));
        }

        public static List<Dictionary<string, object>> ListLogs(string keyword)
        {
            string sql = "SELECT LOG_ID, USER_NAME, ROLE, ACTION, DETAIL, CREATE_TIME FROM operation_log";
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                sql += " WHERE USER_NAME LIKE @k OR ACTION LIKE @k OR DETAIL LIKE @k";
                return Q(sql + " ORDER BY CREATE_TIME DESC LIMIT 500", P("@k", "%" + keyword + "%"));
            }
            return Q(sql + " ORDER BY CREATE_TIME DESC LIMIT 500");
        }

        private static void WriteLogFallback(string action, string target, string detail, Exception ex)
        {
            try
            {
                string dir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                System.IO.Directory.CreateDirectory(dir);
                string file = System.IO.Path.Combine(dir, "operation_log_fallback_" + DateTime.Now.ToString("yyyyMMdd") + ".txt");
                var u = AppState.CurrentLoginUser;
                System.IO.File.AppendAllText(file,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + (u == null ? "-" : u.UserId + "/" + u.RealName) +
                    "\t" + action + "\t" + target + "\t" + detail + "\t写入失败：" + ex.Message + Environment.NewLine,
                    System.Text.Encoding.UTF8);
            }
            catch { }
        }

        // ---------------- 消息 ----------------
        public static void Notify(string target, string title, string content, string type = "系统")
        {
            if (string.IsNullOrWhiteSpace(target)) return;
            try
            {
                Exec("INSERT INTO message_info (MSG_ID,TARGET_USER_ID,TITLE,CONTENT,MSG_TYPE) VALUES(@id,@t,@ti,@c,@ty)",
                    P("@id", AppState.NewLongId()), P("@t", target), P("@ti", Cut(title, 120)),
                    P("@c", Cut(content, 480)), P("@ty", type));
            }
            catch { }
        }

        public static void Notify(MySqlConnection c, MySqlTransaction t, string target, string title, string content, string type = "系统")
        {
            if (string.IsNullOrWhiteSpace(target)) return;
            Exec(c, t, "INSERT INTO message_info (MSG_ID,TARGET_USER_ID,TITLE,CONTENT,MSG_TYPE) VALUES(@id,@t,@ti,@c,@ty)",
                P("@id", AppState.NewLongId()), P("@t", target), P("@ti", Cut(title, 120)),
                P("@c", Cut(content, 480)), P("@ty", type));
        }

        public static List<Dictionary<string, object>> ListMessages(string userId)
        {
            return Q(@"SELECT MSG_ID, TITLE, CONTENT, MSG_TYPE,
                              CASE WHEN IS_READ=0 THEN '未读' ELSE '已读' END AS IS_READ, CREATE_TIME
                       FROM message_info WHERE TARGET_USER_ID=@u ORDER BY IS_READ, CREATE_TIME DESC", P("@u", userId));
        }

        public static void MarkRead(string msgId)
        {
            Exec("UPDATE message_info SET IS_READ=1 WHERE MSG_ID=@id", P("@id", msgId));
        }

        public static int MarkAllRead(string userId)
        {
            return Exec("UPDATE message_info SET IS_READ=1 WHERE TARGET_USER_ID=@u AND IS_READ=0", P("@u", userId));
        }

        private static string Cut(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Length <= max ? s : s.Substring(0, max);
        }
    }
}
