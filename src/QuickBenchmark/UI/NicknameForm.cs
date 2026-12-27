using System.Drawing;
using System.Windows.Forms;
using QuickBenchmark.Core;
using QuickBenchmark.Setup;

namespace QuickBenchmark.UI
{
    /// <summary>Shown before the first result is sent: says what becomes public, and asks for an optional nickname.</summary>
    internal sealed class NicknameForm : Form
    {
        private readonly TextBox _nickname = new TextBox();

        public NicknameForm(string nickname)
        {
            var t = L.T;
            int S(int v) => (int)(v * Dpi.Scale);
            Text = t.HallOfFame;
            Icon = Program.AppIcon;
            Font = new Font("Segoe UI", 14 * Dpi.Scale, FontStyle.Regular, GraphicsUnit.Pixel);
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(460), S(258));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;

            Controls.Add(new Label { Text = t.HallOfFameExplanation, Bounds = new Rectangle(S(20), S(16), S(420), S(128)) });
            Controls.Add(new Label { Text = t.HallOfFameNickname, Bounds = new Rectangle(S(20), S(148), S(420), S(20)) });
            _nickname.Text = nickname ?? "";
            _nickname.MaxLength = HallOfFame.MaxNickname;
            _nickname.Bounds = new Rectangle(S(20), S(170), S(420), S(26));
            Controls.Add(_nickname);
            var ok = new Button { Text = t.HallOfFameConfirm, DialogResult = DialogResult.OK, Bounds = new Rectangle(S(220), S(212), S(106), S(30)) };
            var cancel = new Button { Text = t.CancelDialog, DialogResult = DialogResult.Cancel, Bounds = new Rectangle(S(334), S(212), S(106), S(30)) };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            ActiveControl = _nickname;
        }

        /// <summary>Null when left empty.</summary>
        public string Nickname => string.IsNullOrWhiteSpace(_nickname.Text) ? null : _nickname.Text.Trim();
    }
}
