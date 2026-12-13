using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace UI.Controls.Base
{
    public class Text : Control
    {
        public string Content
        {
            get { return (string)GetValue(ContentProperty); }
            set { SetValue(ContentProperty, value); }
        }
        public static readonly DependencyProperty ContentProperty =
            DependencyProperty.Register("Content",
                typeof(string),
                typeof(Text), new PropertyMetadata(new PropertyChangedCallback(OnPropertyChanged)));
        public bool Value
        {
            get { return (bool)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value",
                typeof(bool),
                typeof(Text), new PropertyMetadata(new PropertyChangedCallback(OnPropertyChanged)));

        private static void OnPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            Text c = (Text)d;

            c.SetContent();

        }

        public string Content_
        {
            get { return (string)GetValue(Content_Property); }
            set { SetValue(Content_Property, value); }
        }
        public static readonly DependencyProperty Content_Property =
            DependencyProperty.Register("Content_", typeof(string), typeof(Text));
        public Text()
        {
            DefaultStyleKey = typeof(Text);
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            SetContent();
        }

        private void SetContent()
        {
            int qIdx = string.IsNullOrEmpty(Content) ? -1 : Content.IndexOf('?');
            int cIdx = qIdx >= 0 ? Content.IndexOf(':', qIdx + 1) : -1;
            if (qIdx == -1 || cIdx == -1)
            {
                return;
            }

            string yes = Content.Substring(qIdx + 1, cIdx - qIdx - 1);
            string no = Content.Substring(cIdx + 1);
            Content_ = Value ? yes : no;
        }
    }
}
