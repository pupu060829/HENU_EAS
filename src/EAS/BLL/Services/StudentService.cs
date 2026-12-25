using System.Collections.Generic;
using EAS.DAL.Repositories;
using EAS.BLL.Security;
using EAS.DAL.State;
using MySqlConnector;
using EAS.DAL;

namespace EAS.BLL.Services
{
    /// <summary>学生业务服务：档案维护、学籍变动、联系方式。</summary>
    public static class StudentService
    {
        private static string DefaultPassword() => PasswordHasher.Hash("123456");

        public static List<Dictionary<string, object>> ListBrief(string keyword)
        {
            // 全校学生名单属教务数据，教师端只需自己开课的花名册（ListForInput），不必放开全集
            AccessControl.ThrowIfNot("查看学生名单", AccessControl.Admin);
            return StudentRepository.ListBrief(keyword);
        }

        public static List<Dictionary<string, object>> ListArchive(string keyword)
        {
            AccessControl.ThrowIfNot("查看学籍档案", AccessControl.Admin);
            return StudentRepository.ListArchive(keyword);
        }

        public static Dictionary<string, object> GetByNo(string no)
        {
            AccessControl.ThrowIfNot("查看学生信息", AccessControl.Admin);
            return StudentRepository.GetByNo(no);
        }

        public static Dictionary<string, object> GetArchiveById(string id)
        {
            AccessControl.ThrowIfNot("查看学籍档案", AccessControl.Admin);
            return StudentRepository.GetByIdAny(id);
        }

        public static Dictionary<string, object> GetSelf(string refId)
        {
            // refId 是 student_info.ID，与登录名（学号）不同，因此用跨主键版本的本人判定
            AccessControl.ThrowIfNotOwner("查看本人档案", refId, AccessControl.Admin);
            return StudentRepository.GetById(refId);
        }

        public static ServiceResult Add(string no, string name, string sex, string major, string dept,
            string grade, string cls, string level, string phone, string email, string enroll, string status)
        {
            ServiceResult deny = AccessControl.Require("新增学生", AccessControl.Admin);
            if (deny != null) return deny;

            if (no.Length > 16) return ServiceResult.Fail("学号长度不能超过 16 个字符");
            if (StudentRepository.CountByNo(no) > 0) return ServiceResult.Fail("学号 " + no + " 已存在，请更换学号");
            if (UserRepository.HasLoginOrId(no)) return ServiceResult.Fail("登录名 " + no + " 已被占用，请更换学号");

            string id = AppState.NewLongId().Substring(0, 16);
            DbClient.InTransaction((conn, tx) =>
            {
                StudentRepository.Insert(conn, tx, id, no, name, sex, major, dept, grade, cls, level, phone, email, enroll, status);
                UserRepository.Insert(conn, tx, no, no, DefaultPassword(), "STUDENT", name, id);
                SystemRepository.Log(conn, tx, "新增学生", no, "学号 " + no + "，姓名 " + name + "，班级 " + cls);
            });
            return ServiceResult.Ok("学生新增成功，初始密码为 123456");
        }

        public static ServiceResult Update(string no, string name, string sex, string major, string dept,
            string grade, string cls, string level, string phone, string email, string enroll, string status)
        {
            ServiceResult deny = AccessControl.Require("编辑学生", AccessControl.Admin);
            if (deny != null) return deny;

            StudentRepository.Update(no, name, sex, major, dept, grade, cls, level, phone, email, enroll, status);
            UserRepository.UpdateRealName(no, name);
            SystemRepository.Log("编辑学生", "学号 " + no + "，姓名 " + name);
            return ServiceResult.Ok("学生信息已保存");
        }

        public static ServiceResult Delete(string no, string name)
        {
            // 删除是逻辑删除 + 停用账号，属高危操作；绕过界面直接调用同样必须被拦住
            ServiceResult deny = AccessControl.Require("删除学生", AccessControl.Admin);
            if (deny != null) return deny;

            DbClient.InTransaction((conn, tx) =>
            {
                StudentRepository.LogicalDelete(conn, tx, no);
                UserRepository.SetStatus(conn, tx, no, 0);
                SystemRepository.Log(conn, tx, "删除学生", no, "学号 " + no + " 逻辑删除并停用账号");
            });
            return ServiceResult.Ok("学生已删除");
        }

        public static ServiceResult ResetPassword(string no, string name)
        {
            // 重置密码等于把账号交给调用者，必须限定为教务管理员
            ServiceResult deny = AccessControl.Require("重置学生密码", AccessControl.Admin);
            if (deny != null) return deny;

            int n = 0;
            DbClient.InTransaction((conn, tx) =>
            {
                n = UserRepository.UpdatePassword(conn, tx, no, DefaultPassword());
                if (n == 0) return;
                SystemRepository.Log(conn, tx, "重置密码", no, "学生 " + no + " 密码已重置为 123456");
                SystemRepository.Notify(conn, tx, no, "密码重置", "您的登录密码已重置为 123456，请登录后及时修改。");
            });
            return n == 0
                ? ServiceResult.Fail("该学生尚未创建登录账号，请先检查账号数据")
                : ServiceResult.Ok("密码已重置为 123456，并已通知学生");
        }

        public static ServiceResult ChangeStatus(string id, string studentNo, string studentName,
            string current, string status, string note)
        {
            ServiceResult deny = AccessControl.Require("学籍变动", AccessControl.Admin);
            if (deny != null) return deny;

            if (status.Length == 0) return ServiceResult.Fail("请选择新状态");
            if (status == current) return ServiceResult.Fail("新状态与当前状态相同，无需变更");

            bool disabled = status == "退学" || status == "毕业";
            bool enabled = status == "在读";
            var u = AppState.CurrentLoginUser;

            DbClient.InTransaction((conn, tx) =>
            {
                StudentRepository.SetStatus(conn, tx, id, status);
                StudentRepository.InsertStatusChange(conn, tx, AppState.NewLongId(), studentNo, current, status,
                    note, u == null ? "" : u.UserId, u == null ? "" : u.RealName);
                if (disabled) UserRepository.SetStatus(conn, tx, studentNo, 0);
                else if (enabled) UserRepository.SetStatus(conn, tx, studentNo, 1);
                SystemRepository.Log(conn, tx, "学籍变动", studentNo,
                    "学生 " + studentNo + "（" + studentName + "）学籍状态由 " + current + " 变更为 " + status +
                    (note.Length > 0 ? "，说明：" + note : ""));
                SystemRepository.Notify(conn, tx, studentNo, "学籍状态变更",
                    "您的学籍状态已变更为「" + status + "」" + (note.Length > 0 ? "，说明：" + note : ""), "系统");
            });

            string tail = disabled ? "，该生账号已停用" : enabled ? "，该生账号已恢复启用" : "";
            return ServiceResult.Ok("学籍状态已变更为 " + status + tail);
        }

        public static ServiceResult UpdateContact(string id, string phone, string email, string address)
        {
            ServiceResult deny = AccessControl.RequireOwner("修改联系方式", id, AccessControl.Admin);
            if (deny != null) return deny;

            StudentRepository.UpdateContact(id, phone, email, address);
            SystemRepository.Log("修改联系方式", "电话：" + phone + "，邮箱：" + email + "，地址：" + address);
            return ServiceResult.Ok("联系方式修改成功");
        }
    }
}
