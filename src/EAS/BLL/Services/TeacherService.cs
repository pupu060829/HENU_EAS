using System.Collections.Generic;
using EAS.DAL.Repositories;
using EAS.BLL.Security;
using EAS.DAL;

namespace EAS.BLL.Services
{
    /// <summary>教师业务服务：档案维护、联系方式、密码重置。</summary>
    public static class TeacherService
    {
        private static string DefaultPassword() => PasswordHasher.Hash("123456");

        public static List<Dictionary<string, object>> ListBrief(string keyword)
        {
            AccessControl.ThrowIfNot("查看教师名单", AccessControl.Admin, AccessControl.Teacher);
            return TeacherRepository.ListBrief(keyword);
        }

        public static List<Dictionary<string, object>> ListOptions()
        {
            AccessControl.ThrowIfNot("查看教师选项", AccessControl.Admin, AccessControl.Teacher);
            return TeacherRepository.ListOptions();
        }

        public static Dictionary<string, object> GetById(string id)
        {
            AccessControl.ThrowIfNot("查看教师信息", AccessControl.Admin, AccessControl.Teacher);
            return TeacherRepository.GetById(id);
        }

        public static Dictionary<string, object> GetSelf(string id)
        {
            AccessControl.ThrowIfNotOwner("查看本人信息", id, AccessControl.Admin);
            return TeacherRepository.GetSelf(id);
        }

        public static Dictionary<string, object> GetContact(string id)
        {
            AccessControl.ThrowIfNotOwner("查看本人联系方式", id, AccessControl.Admin);
            return TeacherRepository.GetContact(id);
        }

        public static ServiceResult Add(string id, string name, string sex, string title, string dept,
            string phone, string email, string note)
        {
            ServiceResult deny = AccessControl.Require("新增教师", AccessControl.Admin);
            if (deny != null) return deny;

            if (id.Length > 16) return ServiceResult.Fail("教师编号长度不能超过 16 个字符");
            if (TeacherRepository.CountById(id) > 0) return ServiceResult.Fail("教师编号 " + id + " 已存在，请更换编号");
            if (UserRepository.HasLoginOrId(id)) return ServiceResult.Fail("登录名 " + id + " 已被占用，请更换编号");

            DbClient.InTransaction((conn, tx) =>
            {
                TeacherRepository.Insert(conn, tx, id, name, sex, title, dept, phone, email, note);
                UserRepository.Insert(conn, tx, id, id, DefaultPassword(), "TEACHER", name, id);
                SystemRepository.Log(conn, tx, "新增教师", id, "教师编号 " + id + "，姓名 " + name);
            });
            return ServiceResult.Ok("教师新增成功，初始密码为 123456");
        }

        public static ServiceResult Update(string id, string name, string sex, string title, string dept,
            string phone, string email, string note)
        {
            ServiceResult deny = AccessControl.Require("编辑教师", AccessControl.Admin);
            if (deny != null) return deny;

            TeacherRepository.Update(id, name, sex, title, dept, phone, email, note);
            UserRepository.UpdateRealName(id, name);
            SystemRepository.Log("编辑教师", "教师编号 " + id + "，姓名 " + name);
            return ServiceResult.Ok("教师信息已保存");
        }

        public static ServiceResult Delete(string id, string name)
        {
            ServiceResult deny = AccessControl.Require("删除教师", AccessControl.Admin);
            if (deny != null) return deny;

            int related = TeacherRepository.CountRelatedOffers(id);
            if (related > 0)
                return ServiceResult.Fail("教师 " + name + "（" + id + "）仍关联 " + related +
                    " 条开课记录，请先在【课程管理 - 开课管理】中删除或改派这些开课后再删除该教师。");

            DbClient.InTransaction((conn, tx) =>
            {
                TeacherRepository.LogicalDelete(conn, tx, id);
                UserRepository.SetStatus(conn, tx, id, 0);
                SystemRepository.Log(conn, tx, "删除教师", id, "教师编号 " + id + "，姓名 " + name);
            });
            return ServiceResult.Ok("教师已删除");
        }

        public static ServiceResult ResetPassword(string id, string name)
        {
            ServiceResult deny = AccessControl.Require("重置教师密码", AccessControl.Admin);
            if (deny != null) return deny;

            int n = 0;
            DbClient.InTransaction((conn, tx) =>
            {
                n = UserRepository.UpdatePassword(conn, tx, id, DefaultPassword());
                if (n == 0) return;
                SystemRepository.Log(conn, tx, "重置密码", id, "教师 " + id + " 密码已重置为 123456");
                SystemRepository.Notify(conn, tx, id, "密码重置", "您的登录密码已重置为 123456，请登录后及时修改。");
            });
            return n == 0
                ? ServiceResult.Fail("该教师尚未创建登录账号，请先检查账号数据")
                : ServiceResult.Ok("密码已重置为 123456，并已通知教师");
        }

        public static ServiceResult UpdateContact(string id, string phone, string email, string note)
        {
            ServiceResult deny = AccessControl.RequireOwner("修改联系方式", id, AccessControl.Admin);
            if (deny != null) return deny;

            TeacherRepository.UpdateContact(id, phone, email, note);
            SystemRepository.Log("修改个人信息", "更新电话：" + phone + "，邮箱：" + email);
            return ServiceResult.Ok("个人信息已保存");
        }
    }
}
