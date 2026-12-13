using Core.Librarys.Image;
using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace UI.Controls.Base
{
    public class Img : Control
    {
        private const string DefaultIconFile = "pack://application:,,,/Tai;component/Resources/Icons/defaultIcon.png";

        public CornerRadius Radius
        {
            get { return (CornerRadius)GetValue(RadiusProperty); }
            set { SetValue(RadiusProperty, value); }
        }
        public static readonly DependencyProperty RadiusProperty =
            DependencyProperty.Register("Radius",
                typeof(CornerRadius),
                typeof(Img));

        public string Src
        {
            get { return (string)GetValue(SrcProperty); }
            set { SetValue(SrcProperty, value); }
        }
        public static readonly DependencyProperty SrcProperty =
            DependencyProperty.Register("Src",
                typeof(string),
                typeof(Img), new PropertyMetadata(DefaultIconFile));

        public ImageSource ImageSource
        {
            get { return (ImageSource)GetValue(ImageSourceProperty); }
            set { SetValue(ImageSourceProperty, value); }
        }
        public static readonly DependencyProperty ImageSourceProperty =
            DependencyProperty.Register("ImageSource",
                typeof(ImageSource),
                typeof(Img), new PropertyMetadata(null));

        /// <summary>
        /// 图片链接
        /// </summary>
        public string URL
        {
            get { return (string)GetValue(URLProperty); }
            set { SetValue(URLProperty, value); }
        }
        public static readonly DependencyProperty URLProperty =
            DependencyProperty.Register("URL",
                typeof(string),
                typeof(Img), new PropertyMetadata(new PropertyChangedCallback(OnPropertyChanged)));

        private static void OnPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as Img;
            if (control != null && e.Property == URLProperty && !Equals(e.OldValue, e.NewValue))
            {
                control.Handle(e.NewValue?.ToString());
            }
        }

        public Img()
        {
            DefaultStyleKey = typeof(Img);
            ImageSource = Imager.Load(DefaultIconFile);
        }

        private void Handle(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                Src = DefaultIconFile;
                ImageSource = Imager.Load(DefaultIconFile);
                return;
            }
            if (path.IndexOf("pack:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Src = path;
                ImageSource = Imager.Load(path);
                return;
            }

            string src = path.IndexOf(":", StringComparison.Ordinal) >= 0
                ? path
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);
            Src = File.Exists(src) ? src : DefaultIconFile;
            ImageSource = Imager.Load(Src);
        }
    }
}
