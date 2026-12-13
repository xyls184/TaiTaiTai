using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace UI.Controls.Base
{
    public class Placeholder : Control
    {
        public CornerRadius CornerRadius
        {
            get { return (CornerRadius)GetValue(CornerRadiusProperty); }
            set { SetValue(CornerRadiusProperty, value); }
        }
        public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register("CornerRadius",
            typeof(CornerRadius),
            typeof(Placeholder));

        private Border Flash;
        private Storyboard _storyboard;

        public Placeholder()
        {
            DefaultStyleKey = typeof(Placeholder);
            Loaded += Placeholder_Loaded;
            Unloaded += Placeholder_Unloaded;
            IsVisibleChanged += Placeholder_IsVisibleChanged;
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            Flash = GetTemplateChild("Flash") as Border;
            UpdateAnimationState();
        }

        private void Placeholder_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateAnimationState();
        }

        private void Placeholder_Unloaded(object sender, RoutedEventArgs e)
        {
            StopAnimation();
        }

        private void Placeholder_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            UpdateAnimationState();
        }

        private void UpdateAnimationState()
        {
            if (IsLoaded && IsVisible && Flash != null)
            {
                StartAnimation();
            }
            else
            {
                StopAnimation();
            }
        }

        private void StartAnimation()
        {
            if (_storyboard != null || Flash == null)
            {
                return;
            }

            double targetX = ActualWidth > 0 ? ActualWidth + 48 : 160;
            var storyboard = new Storyboard();
            Timeline.SetDesiredFrameRate(storyboard, 30);

            var scrollAnimation = new DoubleAnimation
            {
                From = -48,
                To = targetX,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut },
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                Duration = new Duration(TimeSpan.FromSeconds(1.1))
            };

            Storyboard.SetTarget(scrollAnimation, Flash);
            Storyboard.SetTargetProperty(scrollAnimation, new PropertyPath("RenderTransform.Children[0].X"));
            storyboard.Children.Add(scrollAnimation);

            _storyboard = storyboard;
            _storyboard.Begin(this, true);
        }

        private void StopAnimation()
        {
            if (_storyboard != null)
            {
                _storyboard.Stop(this);
                _storyboard.Remove(this);
                _storyboard = null;
            }
        }
    }
}
