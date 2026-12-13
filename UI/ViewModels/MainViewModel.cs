using Core.Librarys;
using Core.Servicers.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UI.Controls;
using UI.Controls.Base;
using UI.Controls.Navigation.Models;
using UI.Controls.Window;
using UI.Models;
using UI.Views;

namespace UI.ViewModels
{
    public class MainViewModel : MainWindowModel
    {
        private readonly IServiceProvider serviceProvider;
        private readonly IAppConfig appConfig;
        public Command OnSelectedCommand { get; set; }
        public Command GotoPageCommand { get; set; }

        private string[] pages = { nameof(IndexPage), nameof(ChartPage), nameof(DataPage), nameof(CategoryPage), nameof(FocusPage), nameof(RhythmPage) };
        public MainViewModel(
            IServiceProvider serviceProvider,
            IAppConfig appConfig,
            IMain main
            )
        {
            this.serviceProvider = serviceProvider;
            this.appConfig = appConfig;

            ServiceProvider = serviceProvider;

            OnSelectedCommand = new Command(new Action<object>(OnSelectedCommandHandle));
            GotoPageCommand = new Command(new Action<object>(OnGotoPageCommand));


            Items = new System.Collections.ObjectModel.ObservableCollection<Controls.Navigation.Models.NavigationItemModel>();

            PropertyChanged += MainViewModel_PropertyChanged;
            L10n.LanguageChanged += OnLanguageChanged;

            InitNavigation();
        }

        private void OnLanguageChanged(object sender, EventArgs e)
        {
            if (Items == null) return;
            string[] titles =
            {
                L10n.T("概览", "Overview"),
                L10n.T("统计", "Stats"),
                L10n.T("详细", "Details"),
                L10n.T("分类", "Categories"),
                L10n.T("专注", "Focus"),
                L10n.T("节律", "Rhythm")
            };
            for (int i = 0; i < Items.Count && i < titles.Length; i++)
            {
                var item = Items[i];
                item.Title = titles[i];
                Items[i] = item;
            }
        }



        private void MainViewModel_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Uri))
            {
                if (Uri == nameof(IndexPage))
                {
                    Data = null;
                }
                IsSettingsSelected = Uri == nameof(SettingPage);
                if (!IsSettingsSelected && NavSelectedItem == null)
                {
                    var match = Items.FirstOrDefault(m => m.Uri == Uri);
                    if (match != null)
                    {
                        NavSelectedItem = match;
                    }
                }
            }
        }

        public void LoadDefaultPage()
        {
            int startPageIndex = appConfig.GetConfig().General.StartPage;
            if (startPageIndex < 0 || startPageIndex >= Items.Count)
            {
                startPageIndex = 0;
            }
            NavSelectedItem = Items[startPageIndex];
            IsSettingsSelected = false;
            Uri = NavSelectedItem.Uri;
        }


        private void OnGotoPageCommand(object obj)
        {
            string targetUri = obj?.ToString();
            if (string.IsNullOrEmpty(targetUri))
            {
                return;
            }
            if (targetUri == nameof(SettingPage))
            {
                NavSelectedItem = null;
                IsSettingsSelected = true;
            }
            else
            {
                IsSettingsSelected = false;
            }
            Uri = targetUri;
        }

        private void OnSelectedCommandHandle(object obj)
        {
            if (NavSelectedItem != null && !string.IsNullOrEmpty(NavSelectedItem.Uri))
            {
                IsSettingsSelected = false;
                Uri = NavSelectedItem.Uri;
            }
        }

        private void InitNavigation()
        {
            IndexUriList = new List<string>();
            IndexUriList.AddRange(pages);
            IndexUriList.Add(nameof(SettingPage));

            Items.Add(new Controls.Navigation.Models.NavigationItemModel()
            {
                UnSelectedIcon = Controls.Base.IconTypes.Home,
                SelectedIcon = IconTypes.HomeSolid,
                Title = L10n.T("概览", "Overview"),
                Uri = nameof(IndexPage),
                ID = -1

            });
            Items.Add(new Controls.Navigation.Models.NavigationItemModel()
            {
                UnSelectedIcon = Controls.Base.IconTypes.ZeroBars,
                SelectedIcon = IconTypes.FourBars,
                Title = L10n.T("统计", "Stats"),
                ID = 1,
                Uri = nameof(ChartPage),

            });
            Items.Add(new Controls.Navigation.Models.NavigationItemModel()
            {
                UnSelectedIcon = Controls.Base.IconTypes.Calendar,
                SelectedIcon = IconTypes.CalendarSolid,
                //Icon = Controls.Base.IconTypes.BIDashboard,
                Title = L10n.T("详细", "Details"),
                ID = 2,
                Uri = nameof(DataPage),

            });
            Items.Add(new Controls.Navigation.Models.NavigationItemModel()
            {
                UnSelectedIcon = Controls.Base.IconTypes.EndPoint,
                SelectedIcon = IconTypes.EndPointSolid,
                Title = L10n.T("分类", "Categories"),
                ID = 3,
                Uri = nameof(CategoryPage),

            });
            Items.Add(new Controls.Navigation.Models.NavigationItemModel()
            {
                UnSelectedIcon = Controls.Base.IconTypes.Stopwatch,
                SelectedIcon = IconTypes.Stopwatch,
                Title = L10n.T("专注", "Focus"),
                ID = 4,
                Uri = nameof(FocusPage),
            });
            Items.Add(new Controls.Navigation.Models.NavigationItemModel()
            {
                UnSelectedIcon = Controls.Base.IconTypes.Health,
                SelectedIcon = IconTypes.Health,
                Title = L10n.T("节律", "Rhythm"),
                ID = 5,
                Uri = nameof(RhythmPage),
            });
        }

        public void Toast(string content, ToastType type = ToastType.Info, IconTypes icon = IconTypes.Accept)
        {
            ToastContent = content;
            ToastIcon = icon;
            ToastType = type;
            IsShowToast = true;

        }

        /// <summary>
        /// 显示一条错误的提醒消息
        /// </summary>
        /// <param name="message_">消息内容</param>
        public void Error(string message_)
        {
            Toast(message_, ToastType.Error, IconTypes.Error);
        }
        /// <summary>
        /// 显示一条普通提醒消息
        /// </summary>
        /// <param name="message_">消息内容</param>
        public void Info(string message_)
        {
            Toast(message_, ToastType.Info, IconTypes.Info);
        }
        /// <summary>
        /// 显示一条成功的提醒消息
        /// </summary>
        /// <param name="message_">消息内容</param>
        public void Success(string message_)
        {
            Toast(message_, ToastType.Success, IconTypes.Accept);
        }
    }
}
