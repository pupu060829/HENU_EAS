using System;
using EAS.DAL.State;

namespace EAS.BLL.Services
{
    /// <summary>
    /// 访问控制（业务层）：把“谁能调用这个用例”的判定从页面搬到服务层。
    /// <para>页面里的角色判断只负责显示与友好提示；真正的准入在这里。
    /// 任何绕过界面的调用（批处理、脚本、将来的接口层）都必须经过本类，
    /// 因此规则不再依附于某个窗口是否被打开。</para>
    /// </summary>
    public static class AccessControl
    {
        public const string Student = "STUDENT";
        public const string Teacher = "TEACHER";
        public const string Admin   = "ADMIN";

        private static CurrentUser _actor;

        /// <summary>当前操作者：默认取登录会话；测试或后台任务可用 <see cref="ActAs(string,string,string)"/> 临时指定。</summary>
        public static CurrentUser Actor => _actor ?? AppState.CurrentLoginUser;

        public static bool IsAuthenticated => Actor != null;

        public static string Role =>
            Actor == null || Actor.Role == null ? "" : Actor.Role.Trim().ToUpperInvariant();

        public static bool IsAdmin   => Role == Admin;
        public static bool IsStudent => Role == Student;
        public static bool IsTeacher => Role == Teacher;

        /// <summary>以指定身份执行一段操作，离开 using 后自动恢复原身份（供测试与后台任务使用）。</summary>
        public static IDisposable ActAs(string role, string userId, string realName = "")
        {
            return ActAs(new CurrentUser
            {
                Role = role,
                UserId = userId,
                LoginName = userId,
                RealName = string.IsNullOrEmpty(realName) ? userId : realName
            });
        }

        public static IDisposable ActAs(CurrentUser user)
        {
            CurrentUser saved = _actor;
            _actor = user;
            return new Restore(saved);
        }

        private sealed class Restore : IDisposable
        {
            private readonly CurrentUser _saved;
            public Restore(CurrentUser saved) { _saved = saved; }
            public void Dispose() { _actor = _saved; }
        }

        /// <summary>角色准入：通过返回 null；不通过返回可直接交给界面显示的失败结果。</summary>
        public static ServiceResult Require(string action, params string[] roles)
        {
            if (Actor == null)
                return ServiceResult.Fail("请先登录后再" + action + "。", "未登录");

            string role = Role;
            for (int i = 0; i < roles.Length; i++)
                if (string.Equals(role, roles[i], StringComparison.OrdinalIgnoreCase)) return null;

            return ServiceResult.Fail("当前身份（" + RoleText(role) + "）无权" + action + "。", "权限不足");
        }

        /// <summary>
        /// 本人准入：操作对象必须与当前登录人一致；特权角色（如管理员代办）放行。
        /// <para>服务层不再信任界面传入的 studentNo / teacherId —— 参数只表示“操作对象”，
        /// 是否允许操作由本方法判定。</para>
        /// </summary>
        public static ServiceResult RequireSelf(string action, string ownerId, params string[] privilegedRoles)
        {
            if (Actor == null)
                return ServiceResult.Fail("请先登录后再" + action + "。", "未登录");

            string role = Role;
            for (int i = 0; i < privilegedRoles.Length; i++)
                if (string.Equals(role, privilegedRoles[i], StringComparison.OrdinalIgnoreCase)) return null;

            if (string.IsNullOrEmpty(ownerId))
                return ServiceResult.Fail("无法确定操作对象，不能" + action + "。", "参数缺失");

            if (!string.Equals(ownerId.Trim(), (Actor.UserId ?? "").Trim(), StringComparison.Ordinal))
                return ServiceResult.Fail("越权操作：" + action + "只能针对本人记录（本次对象 " + ownerId +
                                          "，当前登录 " + (Actor.UserId ?? "") + "）。", "越权操作");

            return null;
        }

        /// <summary>
        /// 本人准入（跨主键版）：ownerId 既可以是登录名（<see cref="CurrentUser.UserId"/>），
        /// 也可以是业务表主键（<see cref="CurrentUser.RefId"/>）。
        /// <para>学生/教师两张业务表的主键与登录名并不总是同一个值（student_info.ID ≠ STUDENT_NO），
        /// 资料页拿的是 RefId，课表页拿的是 UserId，两个都必须认，否则合法用户会被自己挡在门外。</para>
        /// </summary>
        public static ServiceResult RequireOwner(string action, string ownerId, params string[] privilegedRoles)
        {
            if (Actor == null)
                return ServiceResult.Fail("请先登录后再" + action + "。", "未登录");

            string role = Role;
            for (int i = 0; i < privilegedRoles.Length; i++)
                if (string.Equals(role, privilegedRoles[i], StringComparison.OrdinalIgnoreCase)) return null;

            if (string.IsNullOrEmpty(ownerId))
                return ServiceResult.Fail("无法确定操作对象，不能" + action + "。", "参数缺失");

            string target = ownerId.Trim();
            string uid = (Actor.UserId ?? "").Trim();
            string refId = (Actor.RefId ?? "").Trim();

            if (string.Equals(target, uid, StringComparison.Ordinal) ||
                (refId.Length > 0 && string.Equals(target, refId, StringComparison.Ordinal)))
                return null;

            return ServiceResult.Fail("越权操作：" + action + "只能针对本人记录（本次对象 " + ownerId +
                                      "，当前登录 " + uid + "）。", "越权操作");
        }

        /// <summary>事务内 / 抛异常风格的服务方法使用：不满足条件直接抛出，由事务边界回滚。</summary>
        public static void ThrowIfNot(string action, params string[] roles)
        {
            ServiceResult r = Require(action, roles);
            if (r != null) throw new UnauthorizedAccessException(r.Message);
        }

        public static void ThrowIfNotSelf(string action, string ownerId, params string[] privilegedRoles)
        {
            ServiceResult r = RequireSelf(action, ownerId, privilegedRoles);
            if (r != null) throw new UnauthorizedAccessException(r.Message);
        }

        public static void ThrowIfNotOwner(string action, string ownerId, params string[] privilegedRoles)
        {
            ServiceResult r = RequireOwner(action, ownerId, privilegedRoles);
            if (r != null) throw new UnauthorizedAccessException(r.Message);
        }

        public static string RoleText(string role)
        {
            switch ((role ?? "").Trim().ToUpperInvariant())
            {
                case Student: return "学生";
                case Teacher: return "教师";
                case Admin:   return "管理员";
                default:      return "未知角色";
            }
        }
    }
}
