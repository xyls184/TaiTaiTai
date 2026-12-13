using Core.Librarys;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Shapes;
using UI.Controls.DatePickerBar;

namespace UI.Controls.Select
{
    public class DayModel
    {
        public DateTime Day { get; set; }
        public string DayText
        {
            get
            {
                return Day.Day.ToString();
            }
        }
        public bool IsToday
        {
            get
            {
                return Day.Date == DateTime.Now.Date;
            }
        }
        public bool IsOut
        {
            get
            {
                return Day.Date > DateTime.Now.Date;
            }
        }
        public bool IsDisabled { get; set; }
    }
    public class DateSelect : Control
    {
        public DateSelectType SelectType
        {
            get { return (DateSelectType)GetValue(SelectTypeProperty); }
            set { SetValue(SelectTypeProperty, value); }
        }
        public static readonly DependencyProperty SelectTypeProperty =
            DependencyProperty.Register("SelectType",
                typeof(DateSelectType),
                typeof(DateSelect),
                new PropertyMetadata(DateSelectType.Day, new PropertyChangedCallback(OnSelectTypeChanged))
                );

        private static void OnSelectTypeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as DateSelect;
            if (control == null) return;
            control.UpdateDateStr();
            control.UpdateStepStates();
        }
        public DateTime Date
        {
            get { return (DateTime)GetValue(DateProperty); }
            set { SetValue(DateProperty, value); }
        }
        public static readonly DependencyProperty DateProperty =
            DependencyProperty.Register("Date",
                typeof(DateTime),
                typeof(DateSelect),
                new PropertyMetadata(DateTime.Now, new PropertyChangedCallback(onDateChanged))
                );

        private static void onDateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as DateSelect;
            if (control == null) return;
            control.Year = control.Date.Year;
            control.Month = control.Date.Month;
            control.SelectedDay = control.Date.Date;
            control.UpdateDays();
            control.UpdateDateStr();
            control.UpdateStepStates();
        }

        public int Year
        {
            get { return (int)GetValue(YearProperty); }
            set { SetValue(YearProperty, value); }
        }
        public static readonly DependencyProperty YearProperty =
            DependencyProperty.Register("Year",
                typeof(int),
                typeof(DateSelect)
                );

        public int Month
        {
            get { return (int)GetValue(MonthProperty); }
            set { SetValue(MonthProperty, value); }
        }
        public static readonly DependencyProperty MonthProperty =
            DependencyProperty.Register("Month",
                typeof(int),
                typeof(DateSelect)
                );

        public DayModel Day
        {
            get { return (DayModel)GetValue(DayProperty); }
            set { SetValue(DayProperty, value); }
        }
        public static readonly DependencyProperty DayProperty =
            DependencyProperty.Register("Day",
                typeof(DayModel),
                typeof(DateSelect)
                );
        public string DateStr
        {
            get { return (string)GetValue(DateStrProperty); }
            set { SetValue(DateStrProperty, value); }
        }
        public static readonly DependencyProperty DateStrProperty =
            DependencyProperty.Register("DateStr",
                typeof(string),
                typeof(DateSelect)
                );
        public List<DayModel> Days
        {
            get { return (List<DayModel>)GetValue(DaysProperty); }
            set { SetValue(DaysProperty, value); }
        }
        public static readonly DependencyProperty DaysProperty =
            DependencyProperty.Register("Days",
                typeof(List<DayModel>),
                typeof(DateSelect)
                );

        public bool IsOpen
        {
            get { return (bool)GetValue(IsOpenProperty); }
            set { SetValue(IsOpenProperty, value); }
        }
        public static readonly DependencyProperty IsOpenProperty =
            DependencyProperty.Register("IsOpen",
                typeof(bool),
                typeof(DateSelect), new PropertyMetadata(new PropertyChangedCallback(OnPropertyChanged)));

        private static void OnPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as DateSelect;
            if (e.Property == IsOpenProperty)
            {
                control.HandleHook();
            }
        }

        public bool ShowQuickNav
        {
            get { return (bool)GetValue(ShowQuickNavProperty); }
            set { SetValue(ShowQuickNavProperty, value); }
        }
        public static readonly DependencyProperty ShowQuickNavProperty =
            DependencyProperty.Register("ShowQuickNav",
                typeof(bool),
                typeof(DateSelect),
                new PropertyMetadata(true));

        public bool CanStepPrev
        {
            get { return (bool)GetValue(CanStepPrevProperty); }
            set { SetValue(CanStepPrevProperty, value); }
        }
        public static readonly DependencyProperty CanStepPrevProperty =
            DependencyProperty.Register("CanStepPrev",
                typeof(bool),
                typeof(DateSelect),
                new PropertyMetadata(true));

        public bool CanStepNext
        {
            get { return (bool)GetValue(CanStepNextProperty); }
            set { SetValue(CanStepNextProperty, value); }
        }
        public static readonly DependencyProperty CanStepNextProperty =
            DependencyProperty.Register("CanStepNext",
                typeof(bool),
                typeof(DateSelect),
                new PropertyMetadata(false));

        private Win32API.LowLevelKeyboardProc mouseProc;
        private static IntPtr hookMouseID = IntPtr.Zero;
        private IntPtr hook;
        public Command ShowSelectCommand { get; set; }
        public Command SetYearCommand { get; set; }
        public Command SetMonthCommand { get; set; }
        public Command DoneCommand { get; set; }
        public Command StepDateCommand { get; set; }

        private bool IsFirstClick = false;
        private Border SelectContainer;
        private DateTime SelectedDay;
        public DateSelect()
        {
            DefaultStyleKey = typeof(DateSelect);

            ShowSelectCommand = new Command(new Action<object>(OnShowSelect));
            SetYearCommand = new Command(new Action<object>(OnSetYear));
            SetMonthCommand = new Command(new Action<object>(OnSetMonth));
            DoneCommand = new Command(new Action<object>(OnDone));
            StepDateCommand = new Command(new Action<object>(OnStepDate));


            Year = Date.Year;
            Month = Date.Month;

            //Day = new DayModel()
            //{
            //    Day = Date.Date,
            //};

            SelectedDay = Date.Date;
            mouseProc = HookCallback;

            Loaded += DateSelect_Loaded;
            Unloaded += DateSelect_Unloaded;
            MouseLeftButtonUp += Select_MouseLeftButtonUp;
        }

        private void DateSelect_Loaded(object sender, RoutedEventArgs e)
        {
            L10n.LanguageChanged -= OnLanguageChanged;
            L10n.LanguageChanged += OnLanguageChanged;
            UpdateDateStr();
            UpdateStepStates();
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(UpdateDateStr));
        }

        private void DateSelect_Unloaded(object sender, RoutedEventArgs e)
        {
            L10n.LanguageChanged -= OnLanguageChanged;
            if (hook != IntPtr.Zero)
            {
                Win32API.UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }
        }

        private void HandleHook()
        {
            if (IsOpen)
            {
                if (hook != IntPtr.Zero)
                {
                    Win32API.UnhookWindowsHookEx(hook);
                    hook = IntPtr.Zero;
                }
                hook = Win32API.SetMouseHook(mouseProc);
            }
            else
            {
                if (hook != IntPtr.Zero)
                {
                    Win32API.UnhookWindowsHookEx(hook);
                    hook = IntPtr.Zero;
                }
            }
        }
        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {

            if (nCode >= 0)
            {
                if (wParam == (IntPtr)Win32API.WM_LBUTTONUP || wParam == (IntPtr)Win32API.WM_WHEEL)
                {
                    if (!IsFirstClick)
                    {
                        bool isInControl = IsInControl();

                        if (!isInControl)
                        {
                            IsOpen = false;
                        }
                    }
                    IsFirstClick = false;
                }

            }

            return Win32API.CallNextHookEx(hook, nCode, wParam, lParam);
        }
        private bool IsInControl()
        {
            var p = Mouse.GetPosition(SelectContainer);
            if (p.X < 0 || p.Y < 0 || p.X > SelectContainer.ActualWidth || p.Y > SelectContainer.ActualHeight)
            {
                return false;
            }


            return true;
        }
        private void OnDone(object obj)
        {

            Date = new DateTime(Year, Month, Day != null ? int.Parse(Day.DayText) : 1);
            if (Day != null)
            {
                SelectedDay = Day.Day;
            }

            UpdateDateStr();

            IsOpen = false;
        }

        private void OnStepDate(object obj)
        {
            if (obj == null || !int.TryParse(obj.ToString(), out int delta) || delta == 0)
            {
                return;
            }

            DateTime minDate = new DateTime(2020, 1, 1);
            DateTime today = DateTime.Now.Date;
            DateTime target;

            if (SelectType == DateSelectType.Month)
            {
                target = new DateTime(Date.Year, Date.Month, 1).AddMonths(delta);
                DateTime maxMonth = new DateTime(today.Year, today.Month, 1);
                if (target < minDate || target > maxMonth)
                {
                    return;
                }
            }
            else if (SelectType == DateSelectType.Year)
            {
                int targetYear = Date.Year + delta;
                if (targetYear < 2020 || targetYear > today.Year)
                {
                    return;
                }
                target = new DateTime(targetYear, 1, 1);
            }
            else
            {
                target = Date.Date.AddDays(delta);
                if (target < minDate || target > today)
                {
                    return;
                }
            }

            IsOpen = false;
            Date = target;
        }

        private void UpdateStepStates()
        {
            if (Date.Year < 1900)
            {
                return;
            }

            DateTime minDate = new DateTime(2020, 1, 1);
            DateTime today = DateTime.Now.Date;

            if (SelectType == DateSelectType.Month)
            {
                DateTime currentMonth = new DateTime(Date.Year, Date.Month, 1);
                DateTime maxMonth = new DateTime(today.Year, today.Month, 1);
                CanStepPrev = currentMonth > minDate;
                CanStepNext = currentMonth < maxMonth;
            }
            else if (SelectType == DateSelectType.Year)
            {
                CanStepPrev = Date.Year > 2020;
                CanStepNext = Date.Year < today.Year;
            }
            else
            {
                CanStepPrev = Date.Date > minDate;
                CanStepNext = Date.Date < today;
            }
        }

        private void OnSetMonth(object obj)
        {
            int newMonth = Month + int.Parse(obj.ToString());
            if (newMonth < 1 || newMonth > 12)
            {
                return;
            }
            Month = newMonth;

            //Day = new DayModel() { Day = new DateTime(Year, Month, 1).Date };

            UpdateDays();


        }

        private void OnSetYear(object obj)
        {
            int newYear = Year + int.Parse(obj.ToString());
            if (newYear < 2020 || newYear > DateTime.Now.Year)
            {
                return;
            }
            Year = newYear;

            //Day = new DayModel() { Day = new DateTime(Year, Month, 1).Date };

            UpdateDays();
        }

        private void OnShowSelect(object obj)
        {
            IsOpen = true;

            IsFirstClick = true;
        }

        private void SelectContainer_Loaded(object sender, RoutedEventArgs e)
        {
            Debug.WriteLine("加载");
        }

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            SelectContainer = GetTemplateChild("SelectContainer") as Border;

            UpdateDays();

            UpdateDateStr();
            UpdateStepStates();


        }


        private void Select_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
        }

        private void UpdateDays()
        {
            if (Year < 1 || Month < 1 || Month > 12)
            {
                return;
            }
            var list = new List<DayModel>();

            var startDay = new DateTime(Year, Month, 1);
            var startWeekNum = (int)startDay.DayOfWeek;
            startWeekNum = startWeekNum == 0 ? 7 : startWeekNum;
            startWeekNum -= 1;

            //  该月天数
            int days = DateTime.DaysInMonth(Year, Month);
            //  该月最后一天的日期
            var lastDay = new DateTime(Year, Month, days);

            var preAppendDays = new List<DayModel>();
            //  需要向前补日期
            for (int i = startWeekNum; i > 0; i--)
            {
                var date = startDay.AddDays(-i);
                preAppendDays.Add(new DayModel()
                {
                    Day = date.Date,
                    IsDisabled = true,
                });
            }
            list.AddRange(preAppendDays);

            //  当月日期
            for (int i = 1; i < days + 1; i++)
            {
                list.Add(new DayModel() { Day = new DateTime(Year, Month, i).Date });
            }

            Days = list;
            Day = list.Where(m => m.Day == SelectedDay).FirstOrDefault();
        }

        private void UpdateDateStr()
        {
            DateStr = Core.Librarys.L10n.FormatDate(Date);
            if (Date.Date == DateTime.Now.Date)
            {
                DateStr = Core.Librarys.L10n.T("今天", "Today");
            }
            if (SelectType == DateSelectType.Month)
            {
                DateStr = Core.Librarys.L10n.FormatYearMonth(Date);

            }
            else if (SelectType == DateSelectType.Year)
            {
                DateStr = Core.Librarys.L10n.FormatYear(Date);

            }
        }
    }

}
