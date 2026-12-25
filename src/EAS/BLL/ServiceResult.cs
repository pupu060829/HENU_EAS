namespace EAS.BLL
{
    /// <summary>
    /// 业务层统一返回结果：携带成功标志与面向用户的提示消息。
    /// 表示层据此决定是否弹窗提示，业务层不直接操作界面。
    /// </summary>
    public class ServiceResult
    {
        public bool Success { get; protected set; }
        public string Message { get; protected set; }
        public string Title { get; protected set; }

        protected ServiceResult() { }

        public static ServiceResult Ok(string message = "") =>
            new ServiceResult { Success = true, Message = message };

        public static ServiceResult Ok(string message, string title) =>
            new ServiceResult { Success = true, Message = message, Title = title };

        public static ServiceResult Fail(string message) =>
            new ServiceResult { Success = false, Message = message };

        public static ServiceResult Fail(string message, string title) =>
            new ServiceResult { Success = false, Message = message, Title = title };
    }

    /// <summary>带返回值的业务结果。</summary>
    public sealed class ServiceResult<T> : ServiceResult
    {
        public T Data { get; private set; }
        private ServiceResult() { }

        public static ServiceResult<T> Ok(T data, string message = "") =>
            new ServiceResult<T> { Success = true, Data = data, Message = message };

        public static new ServiceResult<T> Fail(string message) =>
            new ServiceResult<T> { Success = false, Message = message };
    }
}
