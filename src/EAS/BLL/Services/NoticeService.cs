using System.Collections.Generic;
using EAS.DAL.Repositories;
using EAS.DAL.State;

namespace EAS.BLL.Services
{
    /// <summary>通知公告业务服务。</summary>
    public static class NoticeService
    {
        public static List<Dictionary<string, object>> ListAll()
        {
            AccessControl.ThrowIfNot("查看公告管理", AccessControl.Admin);
            return NoticeRepository.ListAll();
        }

        public static List<Dictionary<string, object>> ListForRole(string role, string keyword)
            => NoticeRepository.ListForRole(role, keyword);

        public static Dictionary<string, object> Get(string id) => NoticeRepository.Get(id);

        public static Dictionary<string, object> GetAny(string id) => NoticeRepository.GetAny(id);

        public static ServiceResult Add(string title, string content, string type, string target, int top)
        {
            // 公告面向全校（可指定接收对象），发布权等同于广播权，只给教务管理员
            ServiceResult deny = AccessControl.Require("发布公告", AccessControl.Admin);
            if (deny != null) return deny;

            var u = AccessControl.Actor;
            NoticeRepository.Insert(Id(), title, content, type, target,
                u == null ? "" : u.UserId, u == null ? "" : u.RealName, top);
            SystemRepository.Log("发布公告", "发布《" + title + "》（" + type + "，接收对象 " + target + "）");
            return ServiceResult.Ok("公告已发布");
        }

        public static ServiceResult Update(string id, string title, string content, string type, string target, int top)
        {
            ServiceResult deny = AccessControl.Require("编辑公告", AccessControl.Admin);
            if (deny != null) return deny;

            NoticeRepository.Update(id, title, content, type, target, top);
            SystemRepository.Log("编辑公告", "修改公告 " + id + "《" + title + "》");
            return ServiceResult.Ok("公告已更新");
        }

        public static ServiceResult Delete(string id, string title)
        {
            ServiceResult deny = AccessControl.Require("删除公告", AccessControl.Admin);
            if (deny != null) return deny;

            NoticeRepository.Delete(id);
            SystemRepository.Log("删除公告", "删除公告 " + id + "《" + title + "》");
            return ServiceResult.Ok("公告已删除");
        }

        private static string Id() => AppState.NewLongId();
    }
}
