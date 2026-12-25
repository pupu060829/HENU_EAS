using System.Collections.Generic;
using EAS.DAL.Repositories;

namespace EAS.BLL.Services
{
    /// <summary>系统配置、日志、消息查询服务。</summary>
    public static class SystemService
    {
        public static bool SelectionOpen() => SystemRepository.SelectionOpen();
        public static string CurrentSemester() => SystemRepository.CurrentSemester();

        /// <summary>读取系统配置（供备份等基础设施经业务层访问，避免直连数据层）。</summary>
        public static string Config(string key, string def = "") => SystemRepository.Config(key, def);
        public static void SetConfig(string key, string value) => SystemRepository.SetConfig(key, value);

        public static ServiceResult ToggleSelection()
        {
            // 开关选课是教务权限：页面按钮只是入口，准入在服务层
            ServiceResult deny = AccessControl.Require("开放/关闭选课", AccessControl.Admin);
            if (deny != null) return deny;

            bool open = SystemRepository.SelectionOpen();
            SystemRepository.SetConfig("SELECTION_OPEN", open ? "0" : "1");
            SystemRepository.Log("选课开关", open ? "关闭选课" : "开放选课");
            return ServiceResult.Ok(open ? "选课已关闭" : "选课已开放");
        }

        public static ServiceResult SetSemester(string semester)
        {
            ServiceResult deny = AccessControl.Require("设置当前学期", AccessControl.Admin);
            if (deny != null) return deny;

            if (string.IsNullOrEmpty(semester) || !System.Text.RegularExpressions.Regex.IsMatch(semester, @"^\d{4}-\d{4}-[12]$"))
                return ServiceResult.Fail("学期格式应为 2024-2025-1（学年-学年-学期序号）。", "格式不正确");

            SystemRepository.SetConfig("CURRENT_SEMESTER", semester);
            SystemRepository.Log("设置学期", "当前学期设置为 " + semester);
            return ServiceResult.Ok("当前学期已设置为 " + semester);
        }

        public static List<Dictionary<string, object>> ListLogs(string keyword)
        {
            AccessControl.ThrowIfNot("查看操作日志", AccessControl.Admin);
            return SystemRepository.ListLogs(keyword);
        }

        public static List<Dictionary<string, object>> ListMessages(string userId)
        {
            AccessControl.ThrowIfNotSelf("查看本人消息", userId, AccessControl.Admin);
            return SystemRepository.ListMessages(userId);
        }

        public static void MarkRead(string msgId) => SystemRepository.MarkRead(msgId);

        public static ServiceResult MarkAllRead(string userId)
        {
            AccessControl.ThrowIfNotSelf("标记本人消息", userId, AccessControl.Admin);
            int n = SystemRepository.MarkAllRead(userId);
            return ServiceResult.Ok("已将 " + n + " 条消息标记为已读");
        }

        public static void Log(string action, string target, string detail)
            => SystemRepository.Log(action, target, detail);
    }
}
