-- ====================================================================
-- 教务管理系统  数据库初始化脚本
-- 数据库版本 : MySQL 8.0.45 （兼容 MySQL 5.7+）
-- 字符集     : utf8mb4
-- 说明       : 包含建表 + 示例数据 + 默认登录账号
-- ====================================================================

SET NAMES utf8mb4;
SET FOREIGN_KEY_CHECKS = 0;
-- 本脚本是“完全重置”语义，需要全表校准 ENROLLED。MySQL Workbench 默认开启安全更新模式，
-- 不带 WHERE（或 WHERE 未落在键列）的 UPDATE 会报 Error 1175，这里临时关闭，末尾恢复。
SET SQL_SAFE_UPDATES = 0;

DROP DATABASE IF EXISTS educational_sys;
CREATE DATABASE educational_sys DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE educational_sys;

-- ====================================================================
-- 一、统一用户账号表 （登录入口，三角色共用）
-- ====================================================================
DROP TABLE IF EXISTS `user_account`;
CREATE TABLE `user_account` (
  `user_id`     VARCHAR(32)  NOT NULL COMMENT '用户ID（管理员用 ADMIN_ 前缀；教师用 T 前缀；学生直接用学号）',
  `login_name`  VARCHAR(64)  NOT NULL COMMENT '登录名（唯一）',
  `password`    VARCHAR(255) NOT NULL COMMENT '密码哈希：PBKDF2$迭代$盐$哈希（兼容历史 MD5，首次登录自动升级）',
  `role`        VARCHAR(16)  NOT NULL COMMENT '角色：ADMIN / TEACHER / STUDENT',
  `real_name`   VARCHAR(32)  NULL     COMMENT '真实姓名',
  `ref_id`      VARCHAR(32)  NULL     COMMENT '关联业务表主键（student_info.ID 或 teacher_info.TEACHER_ID）',
  `status`      TINYINT(1)   NOT NULL DEFAULT 1 COMMENT '1=启用 0=禁用',
  `FAIL_COUNT`  INT          NOT NULL DEFAULT 0 COMMENT '连续登录失败次数（登录成功后清零）',
  `LOCK_UNTIL`  DATETIME     NULL     COMMENT '锁定截止时间；NULL 或早于当前时间表示未锁定',
  `create_time` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`user_id`),
  UNIQUE KEY `uk_login_name` (`login_name`),
  KEY `idx_role` (`role`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='统一用户账号表';

-- ====================================================================
-- 二、院系 / 专业 / 课程库 （保留原设计、去密文）
-- ====================================================================
DROP TABLE IF EXISTS `department_info`;
CREATE TABLE `department_info` (
  `DEPARTMENT_INDEX` VARCHAR(16) NOT NULL COMMENT '院部索引',
  `DEPARTMENT_NAME`  VARCHAR(64) NOT NULL COMMENT '院部名称',
  `DEPARTMENT_NOTE`  VARCHAR(255) NULL     COMMENT '简介',
  `DELSTATUS`        VARCHAR(2)  NULL DEFAULT '0',
  PRIMARY KEY (`DEPARTMENT_INDEX`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='院部信息';

DROP TABLE IF EXISTS `system_info`;
CREATE TABLE `system_info` (
  `SYSTEM_INDEX`      VARCHAR(16) NOT NULL COMMENT '系部索引',
  `SYSTEM_NAME`       VARCHAR(64) NOT NULL COMMENT '系部名称',
  `SYSTEM_NOTE`       VARCHAR(255) NULL     COMMENT '系部简介',
  `BELONG_DEPARTMENT` VARCHAR(16) NOT NULL COMMENT '所属院部',
  `DELSTATUS`         VARCHAR(2)  NULL DEFAULT '0',
  PRIMARY KEY (`SYSTEM_INDEX`, `BELONG_DEPARTMENT`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='系部信息';

DROP TABLE IF EXISTS `major_info`;
CREATE TABLE `major_info` (
  `MAJOR_INDEX`   VARCHAR(16) NOT NULL COMMENT '专业索引',
  `MAJOR_NAME`    VARCHAR(64) NOT NULL COMMENT '专业名称',
  `MAJOR_NUMBER`  VARCHAR(16) NULL     COMMENT '专业代码',
  `BELONG_SYSTEM` VARCHAR(16) NOT NULL COMMENT '所属系部',
  `MAJOR_LEVEL`   VARCHAR(16) NULL     COMMENT '层次：本科/专科/研究生',
  `MAJOR_NOTE`    VARCHAR(255) NULL,
  `DELSTATUS`     VARCHAR(2)  NULL DEFAULT '0',
  PRIMARY KEY (`MAJOR_INDEX`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='专业信息';

DROP TABLE IF EXISTS `course_pool`;
CREATE TABLE `course_pool` (
  `COURSE_ID`    VARCHAR(16) NOT NULL COMMENT '课程号',
  `COURSE_NAME`  VARCHAR(64) NOT NULL COMMENT '课程名称',
  `COURSE_TYPE`  VARCHAR(16) NULL DEFAULT '必修' COMMENT '必修/选修/公选课',
  `CREDIT`       DECIMAL(3,1) NOT NULL DEFAULT 0 COMMENT '学分',
  `TOTAL_HOURS`  INT         NULL DEFAULT 32 COMMENT '总学时',
  `THEORY_HOURS` INT         NULL DEFAULT 24 COMMENT '理论学时',
  `PRACTICE_HOURS` INT       NULL DEFAULT 8  COMMENT '实践学时',
  `TEXTBOOK`     VARCHAR(255) NULL          COMMENT '教材',
  `DELSTATUS`    VARCHAR(2)  NULL DEFAULT '0',
  PRIMARY KEY (`COURSE_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='课程库（模板）';

DROP TABLE IF EXISTS `major_course`;
CREATE TABLE `major_course` (
  `MAJOR_INDEX` VARCHAR(16) NOT NULL,
  `COURSE_ID`   VARCHAR(16) NOT NULL,
  `SEMESTER`    VARCHAR(16) NULL COMMENT '建议修读学期，如 2024-2025-1',
  PRIMARY KEY (`MAJOR_INDEX`, `COURSE_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='专业培养方案-课程关联';

-- ====================================================================
-- 三、学生 / 教师 业务表（保留原有大部分字段）
-- ====================================================================
DROP TABLE IF EXISTS `student_info`;
CREATE TABLE `student_info` (
  `ID`             VARCHAR(16)  NOT NULL COMMENT '业务主键（UUID）',
  `STUDENT_NAME`   VARCHAR(32)  NULL,
  `STUDENT_NO`     VARCHAR(16)  NOT NULL COMMENT '学号',
  `SEX`            VARCHAR(2)   NULL,
  `MAJOR_NAME`     VARCHAR(64)  NULL COMMENT '专业名称',
  `MAJORNUM`       VARCHAR(16)  NULL COMMENT '专业代码',
  `SYSTEM_NAME`    VARCHAR(64)  NULL COMMENT '系部',
  `GRADE`          VARCHAR(8)   NULL COMMENT '年级，如 2022',
  `CLASS_NAME`     VARCHAR(32)  NULL COMMENT '班级',
  `STUDENT_LEVEL`  VARCHAR(16)  NULL COMMENT '层次 本科/专科',
  `POLITICS`       VARCHAR(16)  NULL,
  `NATION`         VARCHAR(16)  NULL,
  `BIRTHDAY`       DATE         NULL,
  `ID_CARD`        VARCHAR(20)  NULL,
  `PHONE`          VARCHAR(20)  NULL,
  `EMAIL`          VARCHAR(64)  NULL,
  `ADDRESS`        VARCHAR(255) NULL,
  `ENROLLMENT_DATE`DATE         NULL COMMENT '入学日期',
  `STATUS`         VARCHAR(16)  NULL DEFAULT '在读' COMMENT '在读/休学/退学/毕业',
  `DELSTATUS`      VARCHAR(2)   NULL DEFAULT '0',
  PRIMARY KEY (`ID`),
  UNIQUE KEY `uk_student_no` (`STUDENT_NO`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='学生学籍信息';

DROP TABLE IF EXISTS `teacher_info`;
CREATE TABLE `teacher_info` (
  `TEACHER_ID`   VARCHAR(16)  NOT NULL COMMENT '教师编号',
  `TEACHER_NAME` VARCHAR(32)  NULL,
  `TEACHER_SEX`  VARCHAR(2)   NULL,
  `TITLE`        VARCHAR(16)  NULL COMMENT '职称',
  `DEPARTMENT`   VARCHAR(64)  NULL COMMENT '所属系部',
  `PHONE`        VARCHAR(20)  NULL,
  `EMAIL`        VARCHAR(64)  NULL,
  `TEACHER_NOTE` VARCHAR(255) NULL,
  `DELSTATUS`    VARCHAR(2)   NULL DEFAULT '0',
  PRIMARY KEY (`TEACHER_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='教师信息';

-- ====================================================================
-- 四、开课 / 排课 / 选课
-- ====================================================================
DROP TABLE IF EXISTS `course_offering`;
CREATE TABLE `course_offering` (
  `OFFER_ID`       VARCHAR(32) NOT NULL COMMENT '开课编号（主键）',
  `COURSE_ID`      VARCHAR(16) NOT NULL COMMENT '对应课程库',
  `COURSE_NAME`    VARCHAR(64) NOT NULL,
  `SEMESTER`       VARCHAR(16) NOT NULL COMMENT '学期 如 2024-2025-1',
  `TEACHER_ID`     VARCHAR(16) NULL     COMMENT '授课教师',
  `TEACHER_NAME`   VARCHAR(32) NULL,
  `MAX_STUDENTS`   INT         NULL DEFAULT 60 COMMENT '容量',
  `ENROLLED`       INT         NULL DEFAULT 0  COMMENT '已选人数',
  `CREDIT`         DECIMAL(3,1) NULL DEFAULT 0,
  `CLASS_LOCATION` VARCHAR(64) NULL COMMENT '上课地点/教室',
  `STATUS`         VARCHAR(16) NOT NULL DEFAULT '待开课' COMMENT '待开课/进行中/已结课',
  `DELSTATUS`      VARCHAR(2)  NULL DEFAULT '0',
  PRIMARY KEY (`OFFER_ID`),
  KEY `idx_semester` (`SEMESTER`),
  KEY `idx_course_id` (`COURSE_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='开课记录（每学期每门课开一次）';

DROP TABLE IF EXISTS `course_schedule`;
CREATE TABLE `course_schedule` (
  `SCHEDULE_ID` VARCHAR(32) NOT NULL COMMENT '排课编号',
  `OFFER_ID`    VARCHAR(32) NOT NULL COMMENT '对应开课记录',
  `WEEKDAY`     TINYINT     NOT NULL COMMENT '星期几 1-7',
  `START_SECTION` TINYINT   NOT NULL COMMENT '起始节次 1-12',
  `END_SECTION`   TINYINT   NOT NULL COMMENT '结束节次',
  `WEEKS`       VARCHAR(64)  NOT NULL COMMENT '上课周次，如 1-16 或 1-8,10-16',
  `CLASSROOM`   VARCHAR(64)  NULL     COMMENT '教室',
  PRIMARY KEY (`SCHEDULE_ID`),
  KEY `idx_offer_id` (`OFFER_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='排课 / 课表';

-- 单次课调整（调课 / 停课的“例外”）：不改动固定时段，只描述某一次课的变更。
-- 固定时段仍留在 course_schedule；本表记录“原本哪天要上，改成哪天/不上”，
-- 唯一键 (SCHEDULE_ID, ORIGIN_DATE) 保证同一节课只会有一条例外。
DROP TABLE IF EXISTS `schedule_exception`;
CREATE TABLE `schedule_exception` (
  `EXCEPTION_ID`  VARCHAR(32) NOT NULL COMMENT '例外编号',
  `SCHEDULE_ID`   VARCHAR(32) NOT NULL COMMENT '对应 course_schedule.SCHEDULE_ID',
  `OFFER_ID`      VARCHAR(32) NOT NULL COMMENT '对应开课',
  `EXC_TYPE`      VARCHAR(16) NOT NULL DEFAULT '调课' COMMENT '调课 / 停课',
  `ORIGIN_DATE`   DATE        NOT NULL COMMENT '原本上课的日期',
  `ORIGIN_WEEKDAY` TINYINT    NULL     COMMENT '原星期（冗余，便于排查）',
  `ORIGIN_START`  TINYINT     NULL,
  `ORIGIN_END`    TINYINT     NULL,
  `NEW_DATE`      DATE        NULL     COMMENT '调整后的日期；停课时为 NULL',
  `NEW_WEEKDAY`   TINYINT     NULL,
  `NEW_START`     TINYINT     NULL,
  `NEW_END`       TINYINT     NULL,
  `NEW_ROOM`      VARCHAR(64) NULL,
  `APP_ID`        VARCHAR(32) NULL     COMMENT '来源申请编号',
  `NOTE`          VARCHAR(255) NULL,
  `CREATE_TIME`   DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`EXCEPTION_ID`),
  UNIQUE KEY `uk_exc_slot` (`SCHEDULE_ID`,`ORIGIN_DATE`),
  KEY `idx_exc_offer` (`OFFER_ID`),
  KEY `idx_exc_newdate` (`NEW_DATE`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='单次课调整（调课/停课例外）';

DROP TABLE IF EXISTS `student_selection`;
CREATE TABLE `student_selection` (
  `SELECT_ID`   VARCHAR(32) NOT NULL COMMENT '选课编号',
  `STUDENT_NO`  VARCHAR(16) NOT NULL,
  `OFFER_ID`    VARCHAR(32) NOT NULL,
  `COURSE_ID`   VARCHAR(16) NOT NULL,
  `COURSE_NAME` VARCHAR(64) NOT NULL,
  `TEACHER_ID`  VARCHAR(16) NULL,
  `SELECT_TIME` DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `STATUS`      VARCHAR(16) NOT NULL DEFAULT '已选' COMMENT '已选/已退/已通过/未通过',
  PRIMARY KEY (`SELECT_ID`),
  UNIQUE KEY `uk_stu_offer` (`STUDENT_NO`, `OFFER_ID`),
  KEY `idx_offer_id` (`OFFER_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='学生选课记录';

-- ====================================================================
-- 五、成绩 （沿用旧表 + 扩展）
-- ====================================================================
DROP TABLE IF EXISTS `score_info`;
CREATE TABLE `score_info` (
  `SCORE_INDEX`  VARCHAR(32)   NOT NULL COMMENT '成绩索引',
  `STUDENT_NO`   VARCHAR(16)   NOT NULL,
  `OFFER_ID`     VARCHAR(32)   NULL,
  `COURSE_ID`    VARCHAR(16)   NOT NULL,
  `COURSE_NAME`  VARCHAR(64)   NULL,
  `DAILY_SCORE`  DECIMAL(5,2)  NULL COMMENT '平时成绩',
  `MID_SCORE`    DECIMAL(5,2)  NULL COMMENT '期中成绩',
  `LAST_SCORE`   DECIMAL(5,2)  NULL COMMENT '期末成绩',
  `TOTAL_SCORE`  DECIMAL(5,2)  NULL COMMENT '总评成绩（自动计算）',
  `CREDIT_SCORE` DECIMAL(3,1)  NULL COMMENT '获得学分',
  `GPA_POINT`    DECIMAL(3,2)  NULL COMMENT '绩点',
  `IS_PASSED`    TINYINT(1)    NULL COMMENT '1=通过 0=未通过',
  `INPUT_BY`     VARCHAR(16)   NULL COMMENT '录入教师ID',
  `INPUT_TIME`   DATETIME      NULL,
  `IS_PUBLISHED` TINYINT(1)    NOT NULL DEFAULT 0 COMMENT '是否发布',
  `IS_LOCKED`    TINYINT(1)    NOT NULL DEFAULT 0 COMMENT '1=教师已提交锁定，不可直接修改',
  PRIMARY KEY (`SCORE_INDEX`),
  UNIQUE KEY `uk_stu_offer_score` (`STUDENT_NO`,`OFFER_ID`) COMMENT '一名学生在一门开课下只能有一条成绩',
  KEY `idx_student` (`STUDENT_NO`),
  KEY `idx_course`  (`COURSE_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='成绩信息';

-- 免修记录独立成表：免修没有分数，本质是“准予免修并授予学分”的行政事实，
-- 与“修读后取得的成绩”不是一回事。放在 score_info 里会导致：
--   1) 判重只能靠 COURSE_ID，与重修（同一 COURSE_ID 多个 OFFER_ID）语义纠缠；
--   2) OFFER_ID 可空时，唯一键对 NULL 不生效，同一门课可重复登记；
--   3) 成绩单要额外过滤 TOTAL_SCORE IS NULL 的行，统计口径容易出错。
-- 现在：成绩表只放真实成绩，免修单独记账，成绩单由两者合并呈现。
DROP TABLE IF EXISTS `exemption_info`;
CREATE TABLE `exemption_info` (
  `EXEMPT_ID`     VARCHAR(32) NOT NULL COMMENT '免修编号',
  `STUDENT_NO`    VARCHAR(16) NOT NULL,
  `COURSE_ID`     VARCHAR(16) NOT NULL,
  `COURSE_NAME`   VARCHAR(64) NULL,
  `OFFER_ID`      VARCHAR(32) NULL     COMMENT '申请时所在开课，仅作溯源',
  `CREDIT`        DECIMAL(3,1) NOT NULL DEFAULT 0 COMMENT '授予学分',
  `APP_ID`        VARCHAR(32) NULL     COMMENT '来源申请编号',
  `APPROVER_ID`   VARCHAR(32) NULL,
  `APPROVER_NAME` VARCHAR(32) NULL,
  `EXEMPT_TIME`   DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
  `NOTE`          VARCHAR(255) NULL,
  PRIMARY KEY (`EXEMPT_ID`),
  UNIQUE KEY `uk_exempt_stu_course` (`STUDENT_NO`,`COURSE_ID`) COMMENT '同一学生同一课程只能免修一次',
  KEY `idx_exempt_student` (`STUDENT_NO`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='免修记录（独立于成绩）';

-- ====================================================================
-- 六、考试安排 （新增）
-- ====================================================================
DROP TABLE IF EXISTS `exam_arrangement`;
CREATE TABLE `exam_arrangement` (
  `EXAM_ID`        VARCHAR(32) NOT NULL COMMENT '考试编号',
  `OFFER_ID`       VARCHAR(32) NOT NULL,
  `COURSE_ID`      VARCHAR(16) NOT NULL,
  `COURSE_NAME`    VARCHAR(64) NOT NULL,
  `EXAM_TYPE`      VARCHAR(16) NOT NULL DEFAULT '期末' COMMENT '期末/期中/补考/缓考',
  `STUDENT_NO`     VARCHAR(16) NULL COMMENT '个人考试（缓考/补考）所属学号；NULL=整门课统一安排',
  `EXAM_DATE`      DATE        NOT NULL,
  `START_TIME`     TIME        NOT NULL,
  `END_TIME`       TIME        NOT NULL,
  `CLASSROOM`      VARCHAR(64) NULL,
  `INVIGILATOR_ID` VARCHAR(32) NULL COMMENT '监考教师（多人可逗号分隔）',
  `INVIGILATOR_NAME` VARCHAR(128) NULL,
  `STATUS`         VARCHAR(16) NOT NULL DEFAULT '已发布',
  PRIMARY KEY (`EXAM_ID`),
  UNIQUE KEY `uk_exam_person` (`OFFER_ID`,`STUDENT_NO`,`EXAM_TYPE`) COMMENT '同一开课、同一学生、同一考试类型只允许一条（缓考按人唯一；STUDENT_NO 为 NULL 的整课安排不受限）',
  KEY `idx_offer_id` (`OFFER_ID`),
  KEY `idx_exam_student` (`OFFER_ID`,`STUDENT_NO`),
  KEY `idx_date`     (`EXAM_DATE`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='考试安排';

-- ====================================================================
-- 七、申请管理 （重修/缓考/免修/调停课）
-- ====================================================================
DROP TABLE IF EXISTS `application_info`;
CREATE TABLE `application_info` (
  `APP_ID`       VARCHAR(32)  NOT NULL COMMENT '申请编号',
  `APPLICANT_ID` VARCHAR(32)  NOT NULL COMMENT '申请人ID（学号或教师编号）',
  `APPLICANT_NAME` VARCHAR(32) NOT NULL,
  `APPLICANT_ROLE` VARCHAR(16) NOT NULL COMMENT 'STUDENT / TEACHER',
  `APP_TYPE`     VARCHAR(32)  NOT NULL COMMENT '重修/缓考/免修/调课/停课/其他',
  `OFFER_ID`     VARCHAR(32)  NULL,
  `COURSE_ID`    VARCHAR(16)  NULL,
  `COURSE_NAME`  VARCHAR(64)  NULL,
  `ORIGIN_TIME`  DATETIME     NULL     COMMENT '原上课时间（调课用）',
  `NEW_TIME`     DATETIME     NULL     COMMENT '调整后上课时间（调课用）',
  `ADJUST_SCOPE` VARCHAR(16)  NULL     COMMENT '调课范围：整条排课 / 单次课（仅调课用）',
  `REASON`       VARCHAR(500) NOT NULL COMMENT '申请理由',
  `ATTACHMENT`   VARCHAR(255) NULL     COMMENT '附件路径',
  `APP_STATUS`   VARCHAR(16)  NOT NULL DEFAULT '待审批' COMMENT '待审批/已通过/已驳回',
  `APPROVER_ID`  VARCHAR(32)  NULL,
  `APPROVER_NAME` VARCHAR(32) NULL,
  `APPROVE_NOTE` VARCHAR(500) NULL     COMMENT '审批备注',
  `APPROVE_TIME` DATETIME     NULL,
  `CREATE_TIME`  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`APP_ID`),
  KEY `idx_applicant` (`APPLICANT_ID`),
  KEY `idx_status`    (`APP_STATUS`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='申请管理';

-- ====================================================================
-- 八、通知公告
-- ====================================================================
DROP TABLE IF EXISTS `notice`;
CREATE TABLE `notice` (
  `NOTICE_ID`   VARCHAR(32)  NOT NULL COMMENT '公告编号',
  `TITLE`       VARCHAR(128) NOT NULL,
  `CONTENT`     TEXT         NOT NULL,
  `NOTICE_TYPE` VARCHAR(16)  NOT NULL DEFAULT '通知' COMMENT '通知/公告/考试/选课',
  `TARGET_ROLE` VARCHAR(32)  NULL DEFAULT 'ALL' COMMENT 'STUDENT/TEACHER/ADMIN/ALL',
  `PUBLISH_BY`  VARCHAR(32)  NULL,
  `PUBLISH_NAME` VARCHAR(32) NULL,
  `IS_TOP`      TINYINT(1)   NOT NULL DEFAULT 0,
  `CREATE_TIME` DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`NOTICE_ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='通知公告';

-- ====================================================================
-- 九、其他保留表（奖惩、头像 —— 老版本兼容）
-- ====================================================================
DROP TABLE IF EXISTS `reward_info`;
CREATE TABLE `reward_info` (
  `REWARD_INDEX` VARCHAR(16) NOT NULL,
  `STUDENT_NO`   VARCHAR(16) NOT NULL,
  `STUDENT_NAME` VARCHAR(32) NULL,
  `DATE`         DATETIME    NULL,
  `TYPE`         VARCHAR(16) NULL COMMENT '奖励/处分',
  `REWARD_NOTE`  VARCHAR(255) NOT NULL,
  `DELSTATUS`    VARCHAR(2)  NULL DEFAULT '0',
  PRIMARY KEY (`REWARD_INDEX`, `STUDENT_NO`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='奖惩记录';

DROP TABLE IF EXISTS `portrait_img`;
CREATE TABLE `portrait_img` (
  `ID`       VARCHAR(32) NOT NULL,
  `IMG_DATA` LONGBLOB    NULL,
  PRIMARY KEY (`ID`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='头像（二进制存储）';

-- ====================================================================
-- 十、系统配置 / 操作日志 / 消息中心
-- ====================================================================
DROP TABLE IF EXISTS `system_config`;
CREATE TABLE `system_config` (
  `CONFIG_KEY`   VARCHAR(32)  NOT NULL COMMENT '配置键',
  `CONFIG_VALUE` VARCHAR(128) NULL     COMMENT '配置值',
  `NOTE`         VARCHAR(255) NULL     COMMENT '说明',
  PRIMARY KEY (`CONFIG_KEY`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='系统参数配置';

DROP TABLE IF EXISTS `student_status_change`;
CREATE TABLE `student_status_change` (
  `CHANGE_ID`     VARCHAR(32) NOT NULL COMMENT '变动编号',
  `STUDENT_NO`    VARCHAR(16) NOT NULL COMMENT '学号',
  `OLD_STATUS`    VARCHAR(16) NULL COMMENT '变动前状态',
  `NEW_STATUS`    VARCHAR(16) NULL COMMENT '变动后状态',
  `CHANGE_TYPE`   VARCHAR(16) NULL COMMENT '变动类型',
  `CHANGE_NOTE`   VARCHAR(255) NULL COMMENT '变动原因/说明',
  `OPERATOR_ID`   VARCHAR(32) NULL COMMENT '操作人账号',
  `OPERATOR_NAME` VARCHAR(32) NULL COMMENT '操作人姓名',
  `CHANGE_TIME`   DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '变动时间',
  PRIMARY KEY (`CHANGE_ID`),
  KEY `idx_change_stu` (`STUDENT_NO`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='学籍变动历史';

DROP TABLE IF EXISTS `operation_log`;
CREATE TABLE `operation_log` (
  `LOG_ID`      VARCHAR(32) NOT NULL COMMENT '日志编号',
  `USER_ID`     VARCHAR(32) NULL     COMMENT '操作人账号',
  `USER_NAME`   VARCHAR(32) NULL     COMMENT '操作人姓名',
  `ROLE`        VARCHAR(16) NULL     COMMENT '角色',
  `ACTION`      VARCHAR(64) NOT NULL COMMENT '操作动作',
  `TARGET`      VARCHAR(64) NULL     COMMENT '操作对象（如开课号/学号/申请号）',
  `DETAIL`      VARCHAR(500) NULL    COMMENT '操作详情',
  `CREATE_TIME` DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP COMMENT '操作时间',
  PRIMARY KEY (`LOG_ID`),
  KEY `idx_log_user` (`USER_ID`),
  KEY `idx_log_time` (`CREATE_TIME`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='操作日志（审计）';

DROP TABLE IF EXISTS `message_info`;
CREATE TABLE `message_info` (
  `MSG_ID`         VARCHAR(32)  NOT NULL COMMENT '消息编号',
  `TARGET_USER_ID` VARCHAR(32)  NOT NULL COMMENT '接收人账号',
  `TITLE`          VARCHAR(128) NOT NULL COMMENT '消息标题',
  `CONTENT`        VARCHAR(500) NOT NULL COMMENT '消息内容',
  `MSG_TYPE`       VARCHAR(16)  NOT NULL DEFAULT '系统' COMMENT '系统/审批/成绩/调停课',
  `IS_READ`        TINYINT(1)   NOT NULL DEFAULT 0 COMMENT '0=未读 1=已读',
  `CREATE_TIME`    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
  PRIMARY KEY (`MSG_ID`),
  KEY `idx_msg_target` (`TARGET_USER_ID`),
  KEY `idx_msg_read` (`IS_READ`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COMMENT='系统消息（流程推送）';

-- ====================================================================
-- 十一、初始化数据
-- ====================================================================

-- 10.1 院部/系部/专业
INSERT INTO `department_info` (`DEPARTMENT_INDEX`,`DEPARTMENT_NAME`,`DEPARTMENT_NOTE`,`DELSTATUS`) VALUES ('D001','信息工程学院','','0');
INSERT INTO `department_info` (`DEPARTMENT_INDEX`,`DEPARTMENT_NAME`,`DEPARTMENT_NOTE`,`DELSTATUS`) VALUES ('D002','数学与统计学院','','0');
INSERT INTO `department_info` (`DEPARTMENT_INDEX`,`DEPARTMENT_NAME`,`DEPARTMENT_NOTE`,`DELSTATUS`) VALUES ('D003','外国语学院','','0');

INSERT INTO `system_info` (`SYSTEM_INDEX`,`SYSTEM_NAME`,`SYSTEM_NOTE`,`BELONG_DEPARTMENT`,`DELSTATUS`) VALUES ('S001','计算机系','','D001','0');
INSERT INTO `system_info` (`SYSTEM_INDEX`,`SYSTEM_NAME`,`SYSTEM_NOTE`,`BELONG_DEPARTMENT`,`DELSTATUS`) VALUES ('S002','软件工程系','','D001','0');
INSERT INTO `system_info` (`SYSTEM_INDEX`,`SYSTEM_NAME`,`SYSTEM_NOTE`,`BELONG_DEPARTMENT`,`DELSTATUS`) VALUES ('S003','应用数学系','','D002','0');
INSERT INTO `system_info` (`SYSTEM_INDEX`,`SYSTEM_NAME`,`SYSTEM_NOTE`,`BELONG_DEPARTMENT`,`DELSTATUS`) VALUES ('S004','英语系','','D003','0');

INSERT INTO `major_info` (`MAJOR_INDEX`,`MAJOR_NAME`,`MAJOR_NUMBER`,`BELONG_SYSTEM`,`MAJOR_LEVEL`,`MAJOR_NOTE`,`DELSTATUS`) VALUES ('M001','计算机科学与技术','080901','S001','本科','','0');
INSERT INTO `major_info` (`MAJOR_INDEX`,`MAJOR_NAME`,`MAJOR_NUMBER`,`BELONG_SYSTEM`,`MAJOR_LEVEL`,`MAJOR_NOTE`,`DELSTATUS`) VALUES ('M002','软件工程','083502','S002','本科','','0');
INSERT INTO `major_info` (`MAJOR_INDEX`,`MAJOR_NAME`,`MAJOR_NUMBER`,`BELONG_SYSTEM`,`MAJOR_LEVEL`,`MAJOR_NOTE`,`DELSTATUS`) VALUES ('M003','数据科学与大数据技术','080905','S001','本科','','0');
INSERT INTO `major_info` (`MAJOR_INDEX`,`MAJOR_NAME`,`MAJOR_NUMBER`,`BELONG_SYSTEM`,`MAJOR_LEVEL`,`MAJOR_NOTE`,`DELSTATUS`) VALUES ('M004','英语','050201','S004','本科','','0');

-- 10.2 课程库
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C001','高等数学(上)','必修','4.0','64','48','16','《高等数学》第七版 同济大学','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C002','线性代数','必修','3.0','48','36','12','《线性代数》第六版 同济大学','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C003','大学英语(一)','必修','3.0','48','40','8','《新视野大学英语》','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C004','C语言程序设计','必修','3.5','56','32','24','《C Primer Plus》','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C005','数据结构','必修','3.5','56','40','16','《数据结构 C语言版》','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C006','数据库原理','必修','3.0','48','32','16','《数据库系统概论》','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C007','计算机网络','必修','3.0','48','32','16','《计算机网络》第八版 谢希仁','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C008','操作系统','必修','3.5','56','40','16','《计算机操作系统》第四版','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C009','Java程序设计','选修','3.0','48','24','24','《Java核心技术》','0');
INSERT INTO `course_pool` (`COURSE_ID`,`COURSE_NAME`,`COURSE_TYPE`,`CREDIT`,`TOTAL_HOURS`,`THEORY_HOURS`,`PRACTICE_HOURS`,`TEXTBOOK`,`DELSTATUS`) VALUES ('C010','体育','必修','1.0','32','4','28','','0');

-- 10.3 教师
INSERT INTO `teacher_info` (`TEACHER_ID`,`TEACHER_NAME`,`TEACHER_SEX`,`TITLE`,`DEPARTMENT`,`PHONE`,`EMAIL`,`TEACHER_NOTE`,`DELSTATUS`) VALUES ('T001','张老师','男','教授','计算机系','13800000001','zhang@school.edu','主讲高等数学','0');
INSERT INTO `teacher_info` (`TEACHER_ID`,`TEACHER_NAME`,`TEACHER_SEX`,`TITLE`,`DEPARTMENT`,`PHONE`,`EMAIL`,`TEACHER_NOTE`,`DELSTATUS`) VALUES ('T002','李老师','女','副教授','软件工程系','13800000002','li@school.edu','主讲C语言、数据结构','0');
INSERT INTO `teacher_info` (`TEACHER_ID`,`TEACHER_NAME`,`TEACHER_SEX`,`TITLE`,`DEPARTMENT`,`PHONE`,`EMAIL`,`TEACHER_NOTE`,`DELSTATUS`) VALUES ('T003','王老师','男','讲师','计算机系','13800000003','wang@school.edu','主讲数据库原理','0');
INSERT INTO `teacher_info` (`TEACHER_ID`,`TEACHER_NAME`,`TEACHER_SEX`,`TITLE`,`DEPARTMENT`,`PHONE`,`EMAIL`,`TEACHER_NOTE`,`DELSTATUS`) VALUES ('T004','陈老师','女','讲师','英语系','13800000004','chen@school.edu','主讲大学英语','0');

-- 10.4 学生（共 5 位，来自原 SQL 迁移 + 新增）
INSERT INTO `student_info` (`ID`,`STUDENT_NAME`,`STUDENT_NO`,`SEX`,`MAJOR_NAME`,`MAJORNUM`,`SYSTEM_NAME`,`GRADE`,`CLASS_NAME`,`STUDENT_LEVEL`,`POLITICS`,`NATION`,`BIRTHDAY`,`ID_CARD`,`PHONE`,`EMAIL`,`ADDRESS`,`ENROLLMENT_DATE`,`STATUS`,`DELSTATUS`) VALUES ('ST001','林知远','2422010101','男','计算机科学与技术','080901','计算机系','2024','计科2401','本科','','汉族',  '2004-03-15','510000200403150011','13600000001','linzhiyuan@school.edu','四川省绵阳市','2024-09-01','在读','0');
INSERT INTO `student_info` (`ID`,`STUDENT_NAME`,`STUDENT_NO`,`SEX`,`MAJOR_NAME`,`MAJORNUM`,`SYSTEM_NAME`,`GRADE`,`CLASS_NAME`,`STUDENT_LEVEL`,`POLITICS`,`NATION`,`BIRTHDAY`,`ID_CARD`,`PHONE`,`EMAIL`,`ADDRESS`,`ENROLLMENT_DATE`,`STATUS`,`DELSTATUS`) VALUES ('ST002','李四','2422010103','男','软件工程','083502','软件工程系','2024','软工2401','本科','','汉族',  '2004-06-12','510000200406120022','13600000002','lisi@school.edu','四川省南充市','2024-09-01','在读','0');
INSERT INTO `student_info` (`ID`,`STUDENT_NAME`,`STUDENT_NO`,`SEX`,`MAJOR_NAME`,`MAJORNUM`,`SYSTEM_NAME`,`GRADE`,`CLASS_NAME`,`STUDENT_LEVEL`,`POLITICS`,`NATION`,`BIRTHDAY`,`ID_CARD`,`PHONE`,`EMAIL`,`ADDRESS`,`ENROLLMENT_DATE`,`STATUS`,`DELSTATUS`) VALUES ('ST003','王五','2422010104','男','数据科学与大数据技术','080905','计算机系','2024','数科2401','本科','','汉族','2004-01-08','510000200401080033','13600000003','wangwu@school.edu','四川省成都市','2024-09-01','在读','0');
INSERT INTO `student_info` (`ID`,`STUDENT_NAME`,`STUDENT_NO`,`SEX`,`MAJOR_NAME`,`MAJORNUM`,`SYSTEM_NAME`,`GRADE`,`CLASS_NAME`,`STUDENT_LEVEL`,`POLITICS`,`NATION`,`BIRTHDAY`,`ID_CARD`,`PHONE`,`EMAIL`,`ADDRESS`,`ENROLLMENT_DATE`,`STATUS`,`DELSTATUS`) VALUES ('ST004','赵六','2422010105','男','英语','050201','英语系','2024','英语2401','本科','','汉族','2004-07-29','510000200407290044','13600000004','zhaoliu@school.edu','四川省德阳市','2024-09-01','在读','0');
INSERT INTO `student_info` (`ID`,`STUDENT_NAME`,`STUDENT_NO`,`SEX`,`MAJOR_NAME`,`MAJORNUM`,`SYSTEM_NAME`,`GRADE`,`CLASS_NAME`,`STUDENT_LEVEL`,`POLITICS`,`NATION`,`BIRTHDAY`,`ID_CARD`,`PHONE`,`EMAIL`,`ADDRESS`,`ENROLLMENT_DATE`,`STATUS`,`DELSTATUS`) VALUES ('ST005','张三','2422010102','男','软件工程','083502','软件工程系','2024','软工2401','本科','','汉族','2004-02-13','510000200402130055','13600000005','zhangsan@school.edu','四川省绵阳市','2024-09-01','在读','0');

-- 10.5 统一账号表
--   程序新密码统一使用 PBKDF2-HMAC-SHA256（每用户随机盐，见 PasswordHasher）。
--   下面示例数据仍是历史 MD5 值（"123456" 对应的 375EF066B038516A），
--   用于兼容演示：首次登录成功后程序会自动把该账号升级为 PBKDF2 密文，无需手工处理。
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('ADMIN_001','admin','375EF066B038516A','ADMIN','系统管理员',NULL,1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('T001','T001','375EF066B038516A','TEACHER','张老师','T001',1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('T002','T002','375EF066B038516A','TEACHER','李老师','T002',1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('T003','T003','375EF066B038516A','TEACHER','王老师','T003',1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('2422010101','2422010101','375EF066B038516A','STUDENT','林知远','ST001',1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('2422010102','2422010102','375EF066B038516A','STUDENT','张三','ST005',1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('2422010103','2422010103','375EF066B038516A','STUDENT','李四','ST002',1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('2422010104','2422010104','375EF066B038516A','STUDENT','王五','ST003',1,NOW());
INSERT INTO `user_account` (`user_id`,`login_name`,`password`,`role`,`real_name`,`ref_id`,`status`,`create_time`) VALUES ('2422010105','2422010105','375EF066B038516A','STUDENT','赵六','ST004',1,NOW());

-- 10.6 开课（2024-2025学年 第一学期）
INSERT INTO `course_offering` (`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`SEMESTER`,`TEACHER_ID`,`TEACHER_NAME`,`MAX_STUDENTS`,`ENROLLED`,`CREDIT`,`CLASS_LOCATION`,`STATUS`,`DELSTATUS`) VALUES ('O001','C001','高等数学(上)','2024-2025-1','T001','张老师',120,5, '4.0','教A-301','进行中','0');
INSERT INTO `course_offering` (`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`SEMESTER`,`TEACHER_ID`,`TEACHER_NAME`,`MAX_STUDENTS`,`ENROLLED`,`CREDIT`,`CLASS_LOCATION`,`STATUS`,`DELSTATUS`) VALUES ('O002','C002','线性代数','2024-2025-1','T001','张老师',120,5, '3.0','教A-302','进行中','0');
INSERT INTO `course_offering` (`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`SEMESTER`,`TEACHER_ID`,`TEACHER_NAME`,`MAX_STUDENTS`,`ENROLLED`,`CREDIT`,`CLASS_LOCATION`,`STATUS`,`DELSTATUS`) VALUES ('O003','C003','大学英语(一)','2024-2025-1','T004','陈老师',90, 5, '3.0','外语楼-201','进行中','0');
INSERT INTO `course_offering` (`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`SEMESTER`,`TEACHER_ID`,`TEACHER_NAME`,`MAX_STUDENTS`,`ENROLLED`,`CREDIT`,`CLASS_LOCATION`,`STATUS`,`DELSTATUS`) VALUES ('O004','C004','C语言程序设计','2024-2025-1','T002','李老师',60, 5, '3.5','实验楼-A201','进行中','0');
INSERT INTO `course_offering` (`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`SEMESTER`,`TEACHER_ID`,`TEACHER_NAME`,`MAX_STUDENTS`,`ENROLLED`,`CREDIT`,`CLASS_LOCATION`,`STATUS`,`DELSTATUS`) VALUES ('O005','C005','数据结构','2024-2025-1','T002','李老师',60, 0, '3.5','实验楼-A202','进行中','0');
INSERT INTO `course_offering` (`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`SEMESTER`,`TEACHER_ID`,`TEACHER_NAME`,`MAX_STUDENTS`,`ENROLLED`,`CREDIT`,`CLASS_LOCATION`,`STATUS`,`DELSTATUS`) VALUES ('O006','C006','数据库原理','2024-2025-1','T003','王老师',60, 0, '3.0','教B-201','进行中','0');
INSERT INTO `course_offering` (`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`SEMESTER`,`TEACHER_ID`,`TEACHER_NAME`,`MAX_STUDENTS`,`ENROLLED`,`CREDIT`,`CLASS_LOCATION`,`STATUS`,`DELSTATUS`) VALUES ('O007','C010','体育','2024-2025-1', NULL,'体育组',150, 5, '1.0','体育馆','进行中','0');

-- 10.7 排课
INSERT INTO `course_schedule` (`SCHEDULE_ID`,`OFFER_ID`,`WEEKDAY`,`START_SECTION`,`END_SECTION`,`WEEKS`,`CLASSROOM`) VALUES ('S01','O001',1,1,2,'1-16','教A-301');
INSERT INTO `course_schedule` (`SCHEDULE_ID`,`OFFER_ID`,`WEEKDAY`,`START_SECTION`,`END_SECTION`,`WEEKS`,`CLASSROOM`) VALUES ('S02','O002',2,3,4,'1-16','教A-302');
INSERT INTO `course_schedule` (`SCHEDULE_ID`,`OFFER_ID`,`WEEKDAY`,`START_SECTION`,`END_SECTION`,`WEEKS`,`CLASSROOM`) VALUES ('S03','O003',3,1,2,'1-16','外语楼-201');
INSERT INTO `course_schedule` (`SCHEDULE_ID`,`OFFER_ID`,`WEEKDAY`,`START_SECTION`,`END_SECTION`,`WEEKS`,`CLASSROOM`) VALUES ('S04','O004',4,3,4,'1-16','实验楼-A201');
INSERT INTO `course_schedule` (`SCHEDULE_ID`,`OFFER_ID`,`WEEKDAY`,`START_SECTION`,`END_SECTION`,`WEEKS`,`CLASSROOM`) VALUES ('S05','O005',5,1,2,'1-16','实验楼-A202');
INSERT INTO `course_schedule` (`SCHEDULE_ID`,`OFFER_ID`,`WEEKDAY`,`START_SECTION`,`END_SECTION`,`WEEKS`,`CLASSROOM`) VALUES ('S06','O006',1,3,4,'1-16','教B-201');
INSERT INTO `course_schedule` (`SCHEDULE_ID`,`OFFER_ID`,`WEEKDAY`,`START_SECTION`,`END_SECTION`,`WEEKS`,`CLASSROOM`) VALUES ('S07','O007',3,3,4,'1-16','体育馆');

-- 10.8 选课（给 5 位同学各选几门）
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X01','2422010101','O001','C001','高等数学(上)','T001',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X02','2422010101','O002','C002','线性代数',    'T001',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X03','2422010101','O004','C004','C语言程序设计','T002',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X04','2422010101','O007','C010','体育',        NULL,   NOW(),'已选');

INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X05','2422010103','O001','C001','高等数学(上)','T001',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X06','2422010103','O003','C003','大学英语(一)','T004',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X07','2422010103','O004','C004','C语言程序设计','T002',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X08','2422010103','O007','C010','体育',        NULL,   NOW(),'已选');

INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X09','2422010104','O001','C001','高等数学(上)','T001',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X10','2422010104','O004','C004','C语言程序设计','T002',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X11','2422010104','O006','C006','数据库原理',  'T003',NOW(),'已选');

INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X12','2422010105','O003','C003','大学英语(一)','T004',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X13','2422010105','O007','C010','体育',        NULL,   NOW(),'已选');

INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X14','2422010102','O001','C001','高等数学(上)','T001',NOW(),'已选');
INSERT INTO `student_selection` (`SELECT_ID`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`TEACHER_ID`,`SELECT_TIME`,`STATUS`) VALUES ('X15','2422010102','O004','C004','C语言程序设计','T002',NOW(),'已选');

-- 按选课记录校准开课已选人数，保证容量显示与实际数据一致
UPDATE `course_offering` o
SET o.ENROLLED = (SELECT COUNT(*) FROM `student_selection` x
                  WHERE x.OFFER_ID=o.OFFER_ID AND x.STATUS='已选')
WHERE o.OFFER_ID <> '';

-- 10.9 示例成绩
INSERT INTO `score_info` (`SCORE_INDEX`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`DAILY_SCORE`,`MID_SCORE`,`LAST_SCORE`,`TOTAL_SCORE`,`CREDIT_SCORE`,`GPA_POINT`,`IS_PASSED`,`INPUT_BY`,`INPUT_TIME`,`IS_PUBLISHED`) VALUES ('SC01','2422010101','O001','C001','高等数学(上)', 88, 85, 92, 89.2, '4.0','4.00',1,'T001',NOW(),1);
INSERT INTO `score_info` (`SCORE_INDEX`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`DAILY_SCORE`,`MID_SCORE`,`LAST_SCORE`,`TOTAL_SCORE`,`CREDIT_SCORE`,`GPA_POINT`,`IS_PASSED`,`INPUT_BY`,`INPUT_TIME`,`IS_PUBLISHED`) VALUES ('SC02','2422010101','O002','C002','线性代数',    90, 88, 86, 87.4, '3.0','3.70',1,'T001',NOW(),1);
INSERT INTO `score_info` (`SCORE_INDEX`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`DAILY_SCORE`,`MID_SCORE`,`LAST_SCORE`,`TOTAL_SCORE`,`CREDIT_SCORE`,`GPA_POINT`,`IS_PASSED`,`INPUT_BY`,`INPUT_TIME`,`IS_PUBLISHED`) VALUES ('SC03','2422010101','O004','C004','C语言程序设计',85, 80, 75, 78.5, '3.5','3.00',1,'T002',NOW(),1);
INSERT INTO `score_info` (`SCORE_INDEX`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`DAILY_SCORE`,`MID_SCORE`,`LAST_SCORE`,`TOTAL_SCORE`,`CREDIT_SCORE`,`GPA_POINT`,`IS_PASSED`,`INPUT_BY`,`INPUT_TIME`,`IS_PUBLISHED`) VALUES ('SC04','2422010103','O001','C001','高等数学(上)', 65, 70, 68, 67.6, '2.0','1.70',1,'T001',NOW(),1);
INSERT INTO `score_info` (`SCORE_INDEX`,`STUDENT_NO`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`DAILY_SCORE`,`MID_SCORE`,`LAST_SCORE`,`TOTAL_SCORE`,`CREDIT_SCORE`,`GPA_POINT`,`IS_PASSED`,`INPUT_BY`,`INPUT_TIME`,`IS_PUBLISHED`) VALUES ('SC05','2422010103','O004','C004','C语言程序设计',60, 55, 48, 52.6, 0,    0.00,0,'T002',NOW(),1);

-- 按统一成绩规则校准示例数据：总评=平时30%+期中20%+期末50%，绩点=(总评-50)/10（不及格为0）
UPDATE `score_info` SET `TOTAL_SCORE`=89.4, `GPA_POINT`=3.94, `CREDIT_SCORE`=4.0, `IS_PASSED`=1, `IS_LOCKED`=1 WHERE `SCORE_INDEX`='SC01';
UPDATE `score_info` SET `TOTAL_SCORE`=87.6, `GPA_POINT`=3.76, `CREDIT_SCORE`=3.0, `IS_PASSED`=1, `IS_LOCKED`=1 WHERE `SCORE_INDEX`='SC02';
UPDATE `score_info` SET `TOTAL_SCORE`=79.0, `GPA_POINT`=2.90, `CREDIT_SCORE`=3.5, `IS_PASSED`=1, `IS_LOCKED`=1 WHERE `SCORE_INDEX`='SC03';
UPDATE `score_info` SET `TOTAL_SCORE`=67.5, `GPA_POINT`=1.75, `CREDIT_SCORE`=2.0, `IS_PASSED`=1, `IS_LOCKED`=1 WHERE `SCORE_INDEX`='SC04';
UPDATE `score_info` SET `TOTAL_SCORE`=53.0, `GPA_POINT`=0.00, `CREDIT_SCORE`=0.0, `IS_PASSED`=0, `IS_LOCKED`=1 WHERE `SCORE_INDEX`='SC05';

-- 10.10 考试安排
INSERT INTO `exam_arrangement` (`EXAM_ID`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`EXAM_TYPE`,`EXAM_DATE`,`START_TIME`,`END_TIME`,`CLASSROOM`,`INVIGILATOR_ID`,`INVIGILATOR_NAME`,`STATUS`) VALUES ('E001','O001','C001','高等数学(上)','期末','2025-01-06','08:00:00','10:00:00','教A-301','T002,T003','李老师、王老师','已发布');
INSERT INTO `exam_arrangement` (`EXAM_ID`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`EXAM_TYPE`,`EXAM_DATE`,`START_TIME`,`END_TIME`,`CLASSROOM`,`INVIGILATOR_ID`,`INVIGILATOR_NAME`,`STATUS`) VALUES ('E002','O004','C004','C语言程序设计','期末','2025-01-08','14:00:00','16:00:00','实验楼-A201','T001','张老师','已发布');
INSERT INTO `exam_arrangement` (`EXAM_ID`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`EXAM_TYPE`,`EXAM_DATE`,`START_TIME`,`END_TIME`,`CLASSROOM`,`INVIGILATOR_ID`,`INVIGILATOR_NAME`,`STATUS`) VALUES ('E003','O003','C003','大学英语(一)','期末','2025-01-10','08:00:00','10:00:00','外语楼-201','T001,T003','张老师、王老师','已发布');

-- 10.11 示例申请
INSERT INTO `application_info` (`APP_ID`,`APPLICANT_ID`,`APPLICANT_NAME`,`APPLICANT_ROLE`,`APP_TYPE`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`REASON`,`ATTACHMENT`,`APP_STATUS`,`APPROVER_ID`,`APPROVER_NAME`,`APPROVE_NOTE`,`APPROVE_TIME`,`CREATE_TIME`) VALUES ('A001','2422010101','林知远','STUDENT','重修','O004','C004','C语言程序设计','上次成绩不理想，希望重修提高基础','','已通过','ADMIN_001','系统管理员','同意重修申请',NOW(),DATE_SUB(NOW(),INTERVAL 3 DAY));
INSERT INTO `application_info` (`APP_ID`,`APPLICANT_ID`,`APPLICANT_NAME`,`APPLICANT_ROLE`,`APP_TYPE`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`REASON`,`ATTACHMENT`,`APP_STATUS`,`APPROVER_ID`,`APPROVER_NAME`,`APPROVE_NOTE`,`APPROVE_TIME`,`CREATE_TIME`) VALUES ('A002','2422010103','李四','STUDENT','缓考','O004','C004','C语言程序设计','期末考试当日生病，申请缓考','病历.pdf','待审批',NULL,NULL,NULL,NULL,NOW());
INSERT INTO `application_info` (`APP_ID`,`APPLICANT_ID`,`APPLICANT_NAME`,`APPLICANT_ROLE`,`APP_TYPE`,`OFFER_ID`,`COURSE_ID`,`COURSE_NAME`,`REASON`,`ATTACHMENT`,`APP_STATUS`,`APPROVER_ID`,`APPROVER_NAME`,`APPROVE_NOTE`,`APPROVE_TIME`,`CREATE_TIME`) VALUES ('A003','T001','张老师','TEACHER','调课','O001','C001','高等数学(上)','因参加学术会议，申请将第8周周一1-2节调至周三3-4节','','已通过','ADMIN_001','系统管理员','同意调课',NOW(),DATE_SUB(NOW(),INTERVAL 1 DAY));

-- 10.12 通知公告
INSERT INTO `notice` (`NOTICE_ID`,`TITLE`,`CONTENT`,`NOTICE_TYPE`,`TARGET_ROLE`,`PUBLISH_BY`,`PUBLISH_NAME`,`IS_TOP`,`CREATE_TIME`) VALUES ('N001','2024-2025学年第一学期开学通知','全体师生：请于 2024年9月1日 返校报到，9月2日正式上课。','通知','ALL','ADMIN_001','系统管理员',1,NOW());
INSERT INTO `notice` (`NOTICE_ID`,`TITLE`,`CONTENT`,`NOTICE_TYPE`,`TARGET_ROLE`,`PUBLISH_BY`,`PUBLISH_NAME`,`IS_TOP`,`CREATE_TIME`) VALUES ('N002','期末考试安排已发布','教务处已发布 2024-2025学年第一学期 期末考试安排，请同学们及时查询。','公告','STUDENT','ADMIN_001','系统管理员',0,NOW());
INSERT INTO `notice` (`NOTICE_ID`,`TITLE`,`CONTENT`,`NOTICE_TYPE`,`TARGET_ROLE`,`PUBLISH_BY`,`PUBLISH_NAME`,`IS_TOP`,`CREATE_TIME`) VALUES ('N003','选课系统开放','本学期补选课时间为 2024年9月10日 - 9月15日。','通知','STUDENT','ADMIN_001','系统管理员',0,NOW());
INSERT INTO `notice` (`NOTICE_ID`,`TITLE`,`CONTENT`,`NOTICE_TYPE`,`TARGET_ROLE`,`PUBLISH_BY`,`PUBLISH_NAME`,`IS_TOP`,`CREATE_TIME`) VALUES ('N004','监考安排请教师查看','请各位教师登录系统查看期末监考安排，并按时参加监考。','通知','TEACHER','ADMIN_001','系统管理员',0,NOW());

-- 10.13 系统参数（选课开关、当前学期）
INSERT INTO `system_config` (`CONFIG_KEY`,`CONFIG_VALUE`,`NOTE`) VALUES ('SELECTION_OPEN','1','选课开关：1=开放，0=关闭');
INSERT INTO `system_config` (`CONFIG_KEY`,`CONFIG_VALUE`,`NOTE`) VALUES ('CURRENT_SEMESTER','2024-2025-1','当前学期');

-- 10.14 示例消息
INSERT INTO `message_info` (`MSG_ID`,`TARGET_USER_ID`,`TITLE`,`CONTENT`,`MSG_TYPE`,`IS_READ`) VALUES ('MSG001','T001','调课申请已通过','您提交的《高等数学(上)》调课申请已通过审核。','调停课',0);
INSERT INTO `message_info` (`MSG_ID`,`TARGET_USER_ID`,`TITLE`,`CONTENT`,`MSG_TYPE`,`IS_READ`) VALUES ('MSG002','2422010101','成绩已发布','2024-2025学年第一学期部分课程成绩已发布，请及时查询。','成绩',0);

SET FOREIGN_KEY_CHECKS = 1;
SET SQL_SAFE_UPDATES = 1;   -- 恢复安全更新模式（会话级，不影响其他连接）
-- 完成。
