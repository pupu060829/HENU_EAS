using System;
using System.Collections.Generic;
using EAS.DAL.Repositories;
using EAS.BLL.Security;
using EAS.DAL.State;

namespace EAS.BLL.Services
{
    /// <summary>认证与账号服务：登录校验、密码管理、结构升级。</summary>
    public static class AuthService
    {
        /// <summary>连续失败多少次后锁定账号。</summary>
        public const int MaxLoginFail = 5;

        /// <summary>锁定时长（分钟）。</summary>
        public const int LockMinutes = 15;

        /// <summary>
        /// 登录结果。Success 表示通过；否则 Message 为面向用户的提示。
        /// </summary>
        public sealed class LoginOutcome
        {
            public bool Success;
            public string Message;
            public CurrentUser User;
        }

        public static LoginOutcome Login(string loginName, string password, string selectedRole)
        {
            // 锁定判定必须在验密之前：否则爆破者只要在锁定期间继续尝试，
            // 仍然能通过“密码错误”与“密码正确”的响应差异判断出正确口令。
            int remain = UserRepository.LockRemainMinutes(loginName);
            if (remain > 0)
            {
                SystemRepository.Log("登录被拒", loginName,
                    "账号 " + loginName + " 处于锁定状态，剩余 " + remain + " 分钟");
                return new LoginOutcome
                {
                    Success = false,
                    Message = "该账号因连续 " + MaxLoginFail + " 次密码错误已被临时锁定，请 " + remain + " 分钟后再试。"
                };
            }

            var candidates = UserRepository.FindByLogin(loginName, selectedRole);
            if (candidates.Count == 0)
            {
                bool exists = UserRepository.ExistsLogin(loginName);
                return new LoginOutcome
                {
                    Success = false,
                    Message = exists
                        ? "该账号已被禁用，请联系教务处管理员。"
                        : "账号不存在，请检查学号 / 教师编号 / 登录名是否输入正确。"
                };
            }

            Dictionary<string, object> row = null;
            bool needUpgrade = false;
            foreach (var r in candidates)
            {
                bool upgrade;
                if (PasswordHasher.Verify((r["password"] ?? "").ToString(), password, out upgrade))
                {
                    row = r;
                    needUpgrade = upgrade;
                    break;
                }
            }

            if (row == null)
            {
                UserRepository.RecordLoginFail(loginName, MaxLoginFail, LockMinutes);

                // 刚触发的锁定优先于剩余次数：此时计数已被清零，不能再用它算“还可尝试几次”
                int locked = UserRepository.LockRemainMinutes(loginName);
                int left = MaxLoginFail - UserRepository.LoginFailCount(loginName);
                string tail = locked > 0
                    ? "\n连续错误已达 " + MaxLoginFail + " 次，账号已锁定 " + locked + " 分钟。"
                    : "\n连续错误 " + MaxLoginFail + " 次将锁定账号 " + LockMinutes + " 分钟，还可尝试 " + left + " 次。";

                SystemRepository.Log("登录失败", loginName, "账号 " + loginName + " 密码错误" +
                    (locked > 0 ? "（已达上限，账号锁定 " + locked + " 分钟）" : "（剩余 " + left + " 次机会）"));
                return new LoginOutcome { Success = false, Message = "密码错误，请重新输入。" + tail };
            }

            string dbRole = (row["role"] ?? "").ToString().Trim().ToUpperInvariant();
            if (dbRole != "ADMIN" && dbRole != "TEACHER" && dbRole != "STUDENT")
                return new LoginOutcome { Success = false, Message = "该账号的角色配置异常（role=" + dbRole + "），请联系管理员修正。" };

            if (selectedRole.Length > 0 && dbRole != selectedRole)
                return new LoginOutcome
                {
                    Success = false,
                    Message = "您选择的身份与账号实际角色不一致，请重新选择身份后登录。"
                };

            // 验密成功：清空失败计数，避免历史失败次数累加到下次误锁
            UserRepository.ResetLoginFail(loginName);

            if (needUpgrade)
            {
                try
                {
                    UserRepository.UpdatePassword((row["user_id"] ?? "").ToString(), PasswordHasher.Hash(password));
                }
                catch { }
            }

            var user = new CurrentUser
            {
                UserId = (row["user_id"] ?? "").ToString(),
                LoginName = (row["login_name"] ?? "").ToString(),
                Role = dbRole,
                RealName = (row["real_name"] ?? "").ToString(),
                RefId = (row["ref_id"] ?? "").ToString()
            };

            SystemRepository.EnsureSchema();
            SystemRepository.Log("登录系统", user.UserId,
                user.RealName + " 登录教务管理系统（" + RoleText(dbRole) + "）");

            return new LoginOutcome { Success = true, User = user };
        }

        public static string RoleText(string role)
        {
            switch (role)
            {
                case "ADMIN": return "管理员";
                case "TEACHER": return "教师";
                case "STUDENT": return "学生";
                default: return role;
            }
        }

        /// <summary>
        /// 密码复杂度校验（界面在提交前即时提示用）。
        /// 把 <see cref="PasswordHasher"/> 收在业务层内部，界面不必直接依赖安全实现。
        /// </summary>
        public static bool CheckPasswordStrength(string password, out string message)
        {
            return PasswordHasher.IsComplexEnough(password, out message);
        }

        public static string VerifyOldPassword(string userId, string oldPassword)
        {
            var row = UserRepository.GetPassword(userId);
            bool upgrade;
            if (row == null || !PasswordHasher.Verify((row["password"] ?? "").ToString(), oldPassword, out upgrade))
                return "原密码错误。";
            return null;
        }

        public static ServiceResult ChangePassword(string userId, string realName, string newPassword)
        {
            string hash = PasswordHasher.Hash(newPassword);
            int rows = UserRepository.UpdatePassword(userId, hash);
            if (rows > 0)
                SystemRepository.Log("修改密码", userId, "用户 " + realName + " 修改了登录密码");
            return rows > 0
                ? ServiceResult.Ok()
                : ServiceResult.Fail("修改失败，请联系管理员。");
        }
    }
}
