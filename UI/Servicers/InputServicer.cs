using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;

namespace UI.Servicers
{
    public class InputServicer : IInputServicer
    {
        public event InputEventHandler OnKeyDownInput;
        public event InputEventHandler OnKeyUpInput;

        private bool _isStarted = false;

        public void Start()
        {
            if (_isStarted)
            {
                return;
            }
            _isStarted = true;

            EventManager.RegisterClassHandler(
                typeof(System.Windows.Window),
                UIElement.PreviewKeyDownEvent,
                new System.Windows.Input.KeyEventHandler(OnWindowPreviewKeyDown));
            EventManager.RegisterClassHandler(
                typeof(System.Windows.Window),
                UIElement.PreviewKeyUpEvent,
                new System.Windows.Input.KeyEventHandler(OnWindowPreviewKeyUp));
        }

        private void OnWindowPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            Keys key = ToWinFormsKey(e.Key == Key.System ? e.SystemKey : e.Key);
            if (key != Keys.None)
            {
                OnKeyDownInput?.Invoke(this, key);
            }
        }

        private void OnWindowPreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
        {
            Keys key = ToWinFormsKey(e.Key == Key.System ? e.SystemKey : e.Key);
            if (key != Keys.None)
            {
                OnKeyUpInput?.Invoke(this, key);
            }
        }

        private static Keys ToWinFormsKey(Key wpfKey)
        {
            if (wpfKey == Key.None)
            {
                return Keys.None;
            }
            int vk = KeyInterop.VirtualKeyFromKey(wpfKey);
            return (Keys)vk;
        }
    }
}
