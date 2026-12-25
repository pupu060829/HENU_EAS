using System;
using System.Diagnostics;
using System.Windows;
using System.Text;
using System.Windows.Threading;

namespace EAS.UI
{
    /// <summary>应用入口。负责编码注册与未捕获异常的兜底处理。</summary>
    public partial class App : Application
    {
        public App()
        {
            // GB2312 在 .NET Core 之后不再默认可用，旧版密码摘要依赖该编码
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            DispatcherUnhandledException += OnUnhandled;
            AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandled;
        }

        /// <summary>界面线程未捕获异常：提示用户并标记为已处理，避免程序直接退出。</summary>
        private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            Trace.WriteLine("[UI] " + e.Exception);
            MessageBox.Show(
                "操作未能完成，请重试。\n\n" + e.Exception.Message,
                "系统提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            e.Handled = true;
        }

        /// <summary>非界面线程异常：仅记录，进程状态已不可信。</summary>
        private void OnDomainUnhandled(object sender, UnhandledExceptionEventArgs e)
        {
            Trace.WriteLine("[Domain] " + e.ExceptionObject);
        }
    }
}
