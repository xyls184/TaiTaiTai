using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using UI.Controls.Navigation.Models;

namespace UI.Controls.Navigation
{
    public class Navigation : Control
    {
        public bool IsBottomActive
        {
            get { return (bool)GetValue(IsBottomActiveProperty); }
            set { SetValue(IsBottomActiveProperty, value); }
        }
        public static readonly DependencyProperty IsBottomActiveProperty =
            DependencyProperty.Register("IsBottomActive", typeof(bool), typeof(Navigation), new PropertyMetadata(false, new PropertyChangedCallback(OnIsBottomActiveChanged)));

        private static void OnIsBottomActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as Navigation;
            if (control == null) return;
            if (control.BottomExtContent is NavigationItem bottomItem)
            {
                bottomItem.IsSelected = control.IsBottomActive;
            }
            control.ScrollToActive();
        }

        public ContextMenu ItemContextMenu
        {
            get { return (ContextMenu)GetValue(ItemContextMenuProperty); }
            set { SetValue(SelectedItemProperty, value); }
        }
        public static readonly DependencyProperty ItemContextMenuProperty =
            DependencyProperty.Register("ItemContextMenu", typeof(ContextMenu), typeof(Navigation));

        public NavigationItemModel SelectedItem
        {
            get { return (NavigationItemModel)GetValue(SelectedItemProperty); }
            set { SetValue(SelectedItemProperty, value); }
        }
        public static readonly DependencyProperty SelectedItemProperty =
            DependencyProperty.Register("SelectedItem", typeof(NavigationItemModel), typeof(Navigation), new PropertyMetadata(new PropertyChangedCallback(OnSelectedItemChanged)));

        private static void OnSelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as Navigation;
            if (e.NewValue != e.OldValue)
            {
                var newItem = e.NewValue as NavigationItemModel;
                var oldItem = e.OldValue as NavigationItemModel;
                if (newItem != null && control.ItemsDictionary.ContainsKey(newItem.ID))
                {
                    control.ItemsDictionary[newItem.ID].IsSelected = true;
                }
                if (oldItem != null && control.ItemsDictionary.ContainsKey(oldItem.ID))
                {
                    control.ItemsDictionary[oldItem.ID].IsSelected = false;
                }
                control.ScrollToActive();
            }
        }

        public bool IsShowNavigation
        {
            get { return (bool)GetValue(IsShowNavigationProperty); }
            set { SetValue(IsShowNavigationProperty, value); }
        }
        public static readonly DependencyProperty IsShowNavigationProperty =
            DependencyProperty.Register("IsShowNavigation", typeof(bool), typeof(Navigation), new PropertyMetadata(true, new PropertyChangedCallback(OnIsShowNavigationChanged)));

        private static void OnIsShowNavigationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as Navigation;
            if (e.NewValue != e.OldValue)
            {
                if (control.IsShowNavigation && control.Visibility == Visibility.Collapsed && control.WindowWidth > 700)
                {
                    control.Visibility = Visibility.Visible;
                }
                if (!control.IsShowNavigation && control.Visibility == Visibility.Visible)
                {
                    control.Visibility = Visibility.Collapsed;
                }
            }
        }

        public object TopExtContent
        {
            get { return (object)GetValue(TopExtContentProperty); }
            set { SetValue(TopExtContentProperty, value); }
        }
        public static readonly DependencyProperty TopExtContentProperty =
            DependencyProperty.Register("TopExtContent", typeof(object), typeof(Navigation));
        public object BottomExtContent
        {
            get { return (object)GetValue(BottomExtContentProperty); }
            set { SetValue(BottomExtContentProperty, value); }
        }
        public static readonly DependencyProperty BottomExtContentProperty =
            DependencyProperty.Register("BottomExtContent", typeof(object), typeof(Navigation));
        public ObservableCollection<NavigationItemModel> Data
        {
            get
            {
                return (ObservableCollection<NavigationItemModel>)GetValue(DataProperty);
            }
            set
            {
                SetValue(DataProperty, value);
            }
        }
        public static readonly DependencyProperty DataProperty =
            DependencyProperty.Register("Data", typeof(ObservableCollection<NavigationItemModel>), typeof(Navigation), new PropertyMetadata(new PropertyChangedCallback(OnDataChanged)));

        private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as Navigation;
            if (e.NewValue != e.OldValue)
            {
                if (control.Data != null)
                {
                    control.Data.CollectionChanged -= control.Data_CollectionChanged;
                    control.Data.CollectionChanged += control.Data_CollectionChanged;

                    foreach (var item in control.Data)
                    {
                        control.AddItem(item);
                    }
                }
            }
        }

        public double WindowWidth
        {
            get
            {
                return (double)GetValue(WindowWidthProperty);
            }
            set
            {
                SetValue(WindowWidthProperty, value);
            }
        }
        public static readonly DependencyProperty WindowWidthProperty =
            DependencyProperty.Register("WindowWidth", typeof(double), typeof(Navigation), new PropertyMetadata(new PropertyChangedCallback(OnWindowWidthChanged)));

        private static void OnWindowWidthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as Navigation;
            if (control.IsShowNavigation)
            {
                if ((double)e.NewValue <= 700)
                {
                    control.Visibility = Visibility.Collapsed;
                }
                else
                {

                    control.Visibility = Visibility.Visible;
                }
            }
        }


        #region items property


        //protected static PropertyChangedCallback ItemsPropertyChangedCallback = new PropertyChangedCallback(ItemsPropertyChanged);

        //public static DependencyProperty ItemsProperty = DependencyProperty.RegisterAttached("Items", typeof(ObservableCollection<NavigationItemModel>), typeof(Navigation), new PropertyMetadata(null, ItemsPropertyChangedCallback));

        //private static void ItemsPropertyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
        //{
        //    var control = (Navigation)sender;
        //    if (control == null)
        //    {
        //        return;
        //    }
        //    control.UnregisterItems(e.OldValue as ObservableCollection<NavigationItemModel>);
        //    control.RegisterItems(e.NewValue as ObservableCollection<NavigationItemModel>);
        //}

        //public ObservableCollection<NavigationItemModel> Items
        //{
        //    get
        //    {
        //        return (ObservableCollection<NavigationItemModel>)GetValue(ItemsProperty);
        //    }
        //    set
        //    {
        //        SetValue(ItemsProperty, value);
        //    }
        //}

        //protected void UnregisterItems(ObservableCollection<NavigationItemModel> items)
        //{
        //    if (items == null)
        //    {
        //        return;
        //    }
        //    items.CollectionChanged -= ItemsChanged;
        //}

        //protected void RegisterItems(ObservableCollection<NavigationItemModel> items)
        //{
        //    if (items == null)
        //    {
        //        return;
        //    }
        //    items.CollectionChanged += ItemsChanged;
        //}

        //protected virtual void ItemsChanged(object sender, NotifyCollectionChangedEventArgs e)
        //{
        //    if (e.Action == NotifyCollectionChangedAction.Add)
        //    {
        //        foreach (var item in e.NewItems)
        //        {
        //            var data = item as NavigationItemModel;
        //            AddItem(data);
        //        }
        //    }
        //    else if (e.Action == NotifyCollectionChangedAction.Remove)
        //    {
        //        foreach (var item in e.OldItems)
        //        {
        //            var data = item as NavigationItemModel;
        //            RemoveItem(data);
        //        }
        //    }
        //}
        #endregion
        public event RoutedEventHandler OnSelected;
        public event RoutedEventHandler OnMouseRightButtonUP;

        private Grid RootGrid;
        private Grid MenuGrid;
        private ScrollViewer NavScrollViewer;
        private StackPanel ItemsPanel;
        private Dictionary<int, NavigationItem> ItemsDictionary;
        //  选中标记块
        private Border ActiveBlock;
        private TranslateTransform _activeTranslate;
        private ScaleTransform _activeScale;

        public Navigation()
        {
            DefaultStyleKey = typeof(Navigation);
            ItemsDictionary = new Dictionary<int, NavigationItem>();
            Loaded += Navigation_Loaded;
            SizeChanged += (s, e) => ScrollToActive(0);
        }

        private void Navigation_Loaded(object sender, RoutedEventArgs e)
        {
            ScrollToActive(0);
        }

        #region create animation
        private void CreateAnimations()
        {
            if (ActiveBlock != null)
            {
                double centerY = ActiveBlock.Height > 0 ? ActiveBlock.Height / 2.0 : 12.5;
                _activeTranslate = new TranslateTransform(0, 0);
                _activeScale = new ScaleTransform(1, 1, 0, centerY);
                var tfg = new TransformGroup();
                tfg.Children.Add(_activeScale);
                tfg.Children.Add(_activeTranslate);
                ActiveBlock.RenderTransform = tfg;
            }
        }
        #endregion

        #region temp region
        private void Data_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add)
            {
                foreach (var item in e.NewItems)
                {
                    AddItem(item as NavigationItemModel);
                }
            }
            if (e.Action == NotifyCollectionChangedAction.Remove)
            {
                foreach (var item in e.OldItems)
                {
                    RemoveItem(item as NavigationItemModel);
                }
            }
            if (e.Action == NotifyCollectionChangedAction.Replace)
            {
                foreach (var ritem in e.NewItems)
                {
                    var item = ritem as NavigationItemModel;
                    if (item != null && ItemsDictionary.ContainsKey(item.ID))
                    {
                        var id = item.ID;
                        ItemsDictionary[id].Icon = item.UnSelectedIcon;
                        ItemsDictionary[id].Title = item.Title;
                        ItemsDictionary[id].SelectedIcon = item.SelectedIcon;
                    }
                }
            }
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            RootGrid = GetTemplateChild("RootGrid") as Grid;
            MenuGrid = GetTemplateChild("MenuGrid") as Grid;
            if (NavScrollViewer != null)
            {
                NavScrollViewer.ScrollChanged -= NavScrollViewer_ScrollChanged;
            }
            NavScrollViewer = GetTemplateChild("NavScrollViewer") as ScrollViewer;
            if (NavScrollViewer != null)
            {
                NavScrollViewer.ScrollChanged += NavScrollViewer_ScrollChanged;
            }
            ItemsPanel = GetTemplateChild("ItemsPanel") as StackPanel;
            ActiveBlock = GetTemplateChild("ActiveBlock") as Border;

            CreateAnimations();
            Render();
            if (BottomExtContent is NavigationItem bottomItem)
            {
                bottomItem.IsSelected = IsBottomActive;
            }
        }

        private void NavScrollViewer_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            ScrollToActive(0);
        }
        private int CreateID()
        {
            if (ItemsDictionary.Count == 0)
            {
                return 1;
            }
            return ItemsDictionary.Max(m => m.Key) + 1;
        }
        private void AddItem(NavigationItemModel item)
        {
            if (ItemsPanel != null)
            {
                var navItem = new NavigationItem();
                int id = item.ID < -1 ? CreateID() : item.ID;
                if (ItemsDictionary.ContainsKey(id))
                {
                    return;
                }

                item.ID = id;
                navItem.ID = id;
                navItem.Title = item.Title;
                navItem.Icon = item.UnSelectedIcon;
                navItem.SelectedIcon = item.SelectedIcon;
                navItem.IconColor = item.IconColor;
                navItem.BadgeText = item.BadgeText;
                navItem.Uri = item.Uri;

                if (!string.IsNullOrEmpty(item.Title))
                {
                    navItem.MouseUp += NavItem_MouseUp;
                    navItem.Unloaded += (e, c) =>
                    {
                        navItem.MouseUp -= NavItem_MouseUp;
                    };
                }
                ItemsPanel.Children.Add(navItem);
                ItemsDictionary.Add(id, navItem);
                //if (item.IsSelected)
                //{
                //    SelectedItem = item;
                //}
            }
        }

        private void NavItem_MouseUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            var navitem = sender as NavigationItem;
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                //左键选中
                if (SelectedItem == null || SelectedItem.ID != navitem.ID)
                {
                    SelectedItem = Data.Where(m => m.ID == navitem.ID).FirstOrDefault();
                }
                OnSelected?.Invoke(this, null);
            }
            if (e.ChangedButton == System.Windows.Input.MouseButton.Right)
            {
                //右键
                var args = new RoutedEventArgs();
                args.RoutedEvent = e.RoutedEvent;
                args.Source = Data.Where(m => m.ID == navitem.ID).FirstOrDefault();
                OnMouseRightButtonUP?.Invoke(this, args);
            }
        }

        private void RemoveItem(NavigationItemModel item)
        {
            var navItem = ItemsDictionary[item.ID];
            ItemsPanel.Children.Remove(navItem);
            ItemsDictionary.Remove(item.ID);
        }
        private void Render()
        {
            ItemsPanel.Children.Clear();
            ItemsDictionary.Clear();

            if (Data != null)
            {
                foreach (var item in Data)
                {
                    AddItem(item);
                }
            }

            UpdateActiveLocation();
        }
        #endregion
        private void UpdateActiveLocation()
        {
            if (!IsLoaded)
            {
                return;
            }
            if (IsBottomActive && BottomExtContent is NavigationItem bottomItem)
            {
                bottomItem.Loaded += (e, c) =>
                {
                    ScrollToActive(0);
                };
                return;
            }
            if (SelectedItem == null || !ItemsDictionary.ContainsKey(SelectedItem.ID))
            {
                return;
            }
            var item = ItemsDictionary[SelectedItem.ID];
            item.Loaded += (e, c) =>
            {
                ScrollToActive(0);
            };
        }
        private void ScrollToActive(double animationDuration = 0.24)
        {
            //  获取选中项
            if (ActiveBlock == null || _activeTranslate == null || _activeScale == null)
            {
                return;
            }

            NavigationItem targetItem = null;
            if (IsBottomActive && BottomExtContent is NavigationItem bottomItem)
            {
                targetItem = bottomItem;
                bottomItem.IsSelected = true;
            }
            else if (SelectedItem != null && ItemsDictionary.Count > 0 && ItemsDictionary.ContainsKey(SelectedItem.ID))
            {
                targetItem = ItemsDictionary[SelectedItem.ID];
                targetItem.IsSelected = true;
            }

            if (targetItem == null)
            {
                ActiveBlock.Visibility = Visibility.Collapsed;
                return;
            }

            Visual ancestor = (Visual)RootGrid ?? (Visual)MenuGrid ?? this;
            if (!ancestor.IsAncestorOf(targetItem))
            {
                return;
            }

            ActiveBlock.Visibility = Visibility.Visible;
            Point relativePoint = targetItem.TransformToAncestor(ancestor).Transform(new Point(0, 0));
            double itemHeight = targetItem.ActualHeight > 0 ? targetItem.ActualHeight : 60;
            double blockHeight = ActiveBlock.Height > 0 ? ActiveBlock.Height : 22;
            double targetY = relativePoint.Y + (itemHeight - blockHeight) / 2.0;
            _activeScale.CenterY = blockHeight / 2.0;

            if (animationDuration <= 0)
            {
                _activeTranslate.BeginAnimation(TranslateTransform.YProperty, null);
                _activeScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _activeTranslate.Y = targetY;
                _activeScale.ScaleY = 1.0;
                return;
            }

            var slideAnim = new DoubleAnimation
            {
                To = targetY,
                Duration = TimeSpan.FromSeconds(animationDuration),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var stretchAnim = new DoubleAnimation
            {
                From = 1.0,
                To = 1.20,
                AutoReverse = true,
                Duration = TimeSpan.FromSeconds(animationDuration / 2.0),
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };

            _activeTranslate.BeginAnimation(TranslateTransform.YProperty, slideAnim);
            _activeScale.BeginAnimation(ScaleTransform.ScaleYProperty, stretchAnim);
        }
    }
}
