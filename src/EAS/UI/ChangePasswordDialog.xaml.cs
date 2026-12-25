using EAS.DAL.State;
using System.Windows;
using EAS.BLL.Services;

namespace EAS.UI
{
    public partial class ChangePasswordDialog : Window
    {
        public string NewPassword { get; private set; }

        public ChangePasswordDialog()
        {
            InitializeComponent();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            string oldP = OldPwd.Password;
            string newP = NewPwd.Password;
            string cfP  = ConfirmPwd.Password;

            if (string.IsNullOrEmpty(oldP) || string.IsNullOrEmpty(newP) || string.IsNullOrEmpty(cfP))
            {
                MessageBox.Show("请完整填写三项密码。"); return;
            }

            string complexityMsg;
            if (!AuthService.CheckPasswordStrength(newP, out complexityMsg))
            {
                MessageBox.Show(complexityMsg, "密码不符合要求"); return;
            }
            if (newP != cfP)
            {
                MessageBox.Show("两次输入的新密码不一致。"); return;
            }
            if (newP == oldP)
            {
                MessageBox.Show("新密码不能与原密码相同。"); return;
            }

            // 校验旧密码（兼容历史 MD5 密文），由认证服务承担数据访问
            var u = AppState.CurrentLoginUser;
            string err = AuthService.VerifyOldPassword(u.UserId, oldP);
            if (err != null)
            {
                MessageBox.Show(err); return;
            }

            NewPassword = newP;
            DialogResult = true; Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false; Close();
        }
    }
}
