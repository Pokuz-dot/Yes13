using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Avalo;

public partial class MainWindow
{
    private sealed class EquipChoiceOption
    {
        public string Code { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public EquipmentRentalItem? Equipment { get; init; }
        public override string ToString() => Label;
    }

    private sealed class OrderChoiceOption
    {
        public string OrderNum { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public override string ToString() => Label;
    }

    private string _clubSearchQuery = string.Empty;
    private string _clubStatusFilter = "Все";
    private string _equipStatusFilter = "Все";
    private string _requestStatusFilter = "Все";
    private string _penaltyStatusFilter = "Все";

    // страница клуба

    private void ShowClubPage()
    {
        BtnClub.Classes.Add("active");
        BtnHippodrome.Classes.Remove("active");

        var root = new Border
        {
            Background = _clubBg,
            Padding = new Thickness(22, 16),
            ClipToBounds = true
        };

        var layout = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 12
        };

        // шапка
        string headerTitle;
        string headerSubtitle;
        Control[] kpiCards;

        if (IsClient)
        {
            int myRequests = _data.Requests.Count(r => r.UserId == _data.CurrentUser.Id || r.RequesterName == _data.CurrentUser.FullName);
            int myApproved = _data.Orders.Count(o => o.RiderName.Equals(_data.CurrentUser.FullName, StringComparison.OrdinalIgnoreCase));
            decimal myDiscount = _data.GetRiderDiscount(_data.CurrentUser.FullName);

            headerTitle = "Клуб «Аллюр» - Личный кабинет клиента";
            headerSubtitle = "Отправляйте заявки администратору на тренировку, аренду манежа, снаряжения или скидку";
            kpiCards = new Control[]
            {
                CreateKpiCard("Моих заявок", myRequests.ToString(), false),
                CreateKpiCard("Моих занятий", myApproved.ToString(), false),
                CreateKpiCard("Моя скидка", $"{myDiscount:0}%", false)
            };
        }
        else
        {
            int pendingCount = _data.Requests.Count(r => r.Status == "На рассмотрении" && r.RequestType != "Бронь денника");
            int activeSessions = _data.Orders.Count(o => !ClubLogic.IsClosedStatus(o.Status));
            int rentedEquip = _data.Equipment.Count(e => e.Status == "В аренде");

            headerTitle = IsArenaAdmin
                ? "Клуб «Аллюр» - Панель администратора манежа"
                : "Клуб «Аллюр» - Расписание манежа и снаряжение";
            headerSubtitle = IsArenaAdmin
                ? "Обработка заявок клиентов, управление тренировками, снаряжением, скидками и штрафами"
                : "Просмотр расписания тренировок по конкуру и занятости снаряжения";
            kpiCards = new Control[]
            {
                CreateKpiCard("Новых заявок", pendingCount.ToString(), false),
                CreateKpiCard("Активных занятий", activeSessions.ToString(), false),
                CreateKpiCard("Снаряжение в аренде", $"{rentedEquip} / {_data.Equipment.Count}", false)
            };
        }

        var headerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 16
        };

        var titleStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 3,
            Children =
            {
                new TextBlock
                {
                    Text = headerTitle,
                    FontSize = 20,
                    FontWeight = FontWeight.Bold,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis
                },
                new TextBlock
                {
                    Text = headerSubtitle,
                    FontSize = 12,
                    Foreground = _textMediumBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            }
        };

        var kpiRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var card in kpiCards)
            kpiRow.Children.Add(card);

        Grid.SetColumn(titleStack, 0);
        Grid.SetColumn(kpiRow, 1);
        headerGrid.Children.Add(titleStack);
        headerGrid.Children.Add(kpiRow);

        var leftStripe = new Border { Background = _accentOrange };
        var rightBanner = new Border
        {
            Padding = new Thickness(18, 14),
            Child = headerGrid
        };
        Grid.SetColumn(leftStripe, 0);
        Grid.SetColumn(rightBanner, 1);

        var bannerCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = _borderSand,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("5,*"),
                Children = { leftStripe, rightBanner }
            }
        };
        Grid.SetRow(bannerCard, 0);
        layout.Children.Add(bannerCard);

        // вкладки
        var tabsPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6
        };

        if (IsClient)
        {
            if (_clubTabIndex > 3) _clubTabIndex = 0;
            int myUnpaid = _data.Penalties.Count(p =>
                p.RiderName.Equals(_data.CurrentUser.FullName, StringComparison.OrdinalIgnoreCase)
                && p.Status == "Не оплачен");
            string penTabTitle = myUnpaid > 0 ? $"Мои штрафы ({myUnpaid})" : "Мои штрафы";

            tabsPanel.Children.Add(CreateClubSubTabButton("Мои заявки", 0));
            tabsPanel.Children.Add(CreateClubSubTabButton("Аренда снаряжения", 1));
            tabsPanel.Children.Add(CreateClubSubTabButton("Мои занятия", 2));
            tabsPanel.Children.Add(CreateClubSubTabButton(penTabTitle, 3));
        }
        else if (IsArenaAdmin)
        {
            if (_clubTabIndex > 5) _clubTabIndex = 0;
            int pending = _data.Requests.Count(r => r.Status == "На рассмотрении" && r.RequestType != "Бронь денника");
            string reqTabTitle = pending > 0 ? $"Заявки клиентов ({pending})" : "Заявки клиентов";
            int unpaidPenalties = _data.Penalties.Count(p => p.Status == "Не оплачен");
            string penTabTitle = unpaidPenalties > 0 ? $"Штрафы и нарушения ({unpaidPenalties})" : "Штрафы и нарушения";

            tabsPanel.Children.Add(CreateClubSubTabButton(reqTabTitle, 0));
            tabsPanel.Children.Add(CreateClubSubTabButton("Аренда манежа и тренировки", 1));
            tabsPanel.Children.Add(CreateClubSubTabButton("Аренда снаряжения", 2));
            tabsPanel.Children.Add(CreateClubSubTabButton("Всадники и скидки", 3));
            tabsPanel.Children.Add(CreateClubSubTabButton(penTabTitle, 4));
            tabsPanel.Children.Add(CreateClubSubTabButton("Пользователи и роли", 5));
        }
        else
        {
            if (_clubTabIndex > 1) _clubTabIndex = 0;
            tabsPanel.Children.Add(CreateClubSubTabButton("Аренда манежа и тренировки", 0));
            tabsPanel.Children.Add(CreateClubSubTabButton("Аренда снаряжения", 1));
        }

        var tabBar = new Border
        {
            Background = Brush.Parse("#DFD3C5"),
            BorderBrush = _borderSand,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = tabsPanel
        };
        Grid.SetRow(tabBar, 1);
        layout.Children.Add(tabBar);

        // содержимое вкладки
        var tableContainer = new Border
        {
            Background = Brushes.White,
            BorderBrush = _borderSand,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14),
            ClipToBounds = true
        };

        if (IsClient)
        {
            tableContainer.Child = _clubTabIndex switch
            {
                0 => BuildClientRequestsTab(),
                1 => BuildClubEquipmentTab(),
                2 => BuildClubArenaTab(),
                _ => BuildClientPenaltiesTab()
            };
        }
        else if (IsArenaAdmin)
        {
            tableContainer.Child = _clubTabIndex switch
            {
                0 => BuildAdminRequestsTab(),
                1 => BuildClubArenaTab(),
                2 => BuildClubEquipmentTab(),
                3 => BuildClubRidersTab(),
                4 => BuildAdminPenaltiesTab(),
                _ => BuildAdminUsersTab()
            };
        }
        else
        {
            tableContainer.Child = _clubTabIndex switch
            {
                0 => BuildClubArenaTab(),
                _ => BuildClubEquipmentTab()
            };
        }

        Grid.SetRow(tableContainer, 2);
        layout.Children.Add(tableContainer);

        root.Child = layout;
        MainContent.Content = root;

        bool animatePage = _animateClubPageEnter;
        bool animateTab = _animateClubTabEnter;
        _animateClubPageEnter = false;
        _animateClubTabEnter = false;

        if (animatePage)
            AnimateDropDown(layout, "page", offsetY: -18, durationMs: 220, startOpacity: 0.0);
        else if (animateTab && tableContainer.Child is Control tabContent)
            AnimateDropDown(tabContent, "tab", offsetY: -24, durationMs: 210, startOpacity: 0.0);
    }

    private Button CreateClubSubTabButton(string title, int index)
    {
        var btn = new Button { Content = title };
        btn.Classes.Add("subtab-club");
        if (_clubTabIndex == index)
            btn.Classes.Add("active");

        btn.Click += (_, _) =>
        {
            if (_clubTabIndex != index)
                _animateClubTabEnter = true;
            _clubTabIndex = index;
            _clubSearchQuery = string.Empty;
            ShowClubPage();
        };
        return btn;
    }

    // вкладка заявок для клиента

    private Control BuildClientRequestsTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"),
            ColumnSpacing = 8
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск по своим заявкам (конь, манеж, снаряжение, скидка)...",
            Text = _clubSearchQuery
        };
        searchBox.Classes.Add("compact");

        var filterCombo = new ComboBox
        {
            Width = 175,
            ItemsSource = new[] { "Все", "На рассмотрении", "Одобрено", "Отклонено" },
            SelectedItem = _requestStatusFilter
        };
        filterCombo.Classes.Add("compact");

        var btnReqDiscount = new Button { Content = "Запрос скидки" };
        btnReqDiscount.Classes.Add("secondary");

        var btnNewReq = new Button { Content = "+ Тренировка / манеж" };
        btnNewReq.Classes.Add("compact");

        Grid.SetColumn(searchBox, 0);
        Grid.SetColumn(filterCombo, 1);
        Grid.SetColumn(btnReqDiscount, 2);
        Grid.SetColumn(btnNewReq, 3);
        toolbar.Children.Add(searchBox);
        toolbar.Children.Add(filterCombo);
        toolbar.Children.Add(btnReqDiscount);
        toolbar.Children.Add(btnNewReq);

        Grid.SetRow(toolbar, 0);
        grid.Children.Add(toolbar);

        const string cols = "125,135,1.4*,1.1*,105,140";
        var header = CreateTableHeader(cols, new[]
        {
            ("Дата / Время", 0),
            ("Тип заявки", 1),
            ("Объект (конь / инвентарь)", 2),
            ("Манеж и комментарий", 3),
            ("Стоимость", 4),
            ("Статус", 5)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();
            string q = _clubSearchQuery.Trim();

            var filtered = _data.Requests.Where(r =>
            {
                bool isMine = r.UserId == _data.CurrentUser.Id
                    || r.RequesterName.Equals(_data.CurrentUser.FullName, StringComparison.OrdinalIgnoreCase);
                if (!isMine)
                    return false;
                if (_requestStatusFilter != "Все" && r.Status != _requestStatusFilter)
                    return false;
                if (string.IsNullOrEmpty(q))
                    return true;
                return r.TargetName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || r.RequestType.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || r.ArenaZone.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || r.Comment.Contains(q, StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(r => r.Status == "На рассмотрении" ? 0 : r.Status == "Одобрено" ? 1 : 2)
            .ThenByDescending(r => r.CreatedAt)
            .ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = "У вас пока нет заявок. Нажмите кнопку справа, чтобы отправить запрос администратору.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var req = filtered[idx];
                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var cDate = new TextBlock
                {
                    Text = req.RequestedDateTime.ToString("dd.MM.yyyy HH:mm"),
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cType = new TextBlock
                {
                    Text = req.RequestType,
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textMediumBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cTarget = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = req.TargetName,
                            FontSize = 13,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = req.RequestType switch
                            {
                                "Тренировка и манеж" => $"{req.DurationMinutes} мин, {(req.HasTrainer ? "с тренером" : "без тренера")}",
                                "Запрос скидки" => "Присвоение уровня / льготы",
                                _ => "Запрос администратору"
                            },
                            FontSize = 11,
                            Foreground = _textMutedBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };
                bool isRejectedComment = req.Status == "Отклонено" && !string.IsNullOrWhiteSpace(req.Comment);
                bool isApology = isRejectedComment && req.Comment.StartsWith("КСК «Аллюр»", StringComparison.OrdinalIgnoreCase);

                var commentBlock = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(req.Comment) ? "-" : req.Comment,
                    FontSize = 11,
                    FontWeight = isApology ? FontWeight.Medium : FontWeight.Normal,
                    Foreground = isApology ? Brush.Parse("#9F1239") : _textMutedBrown,
                    TextWrapping = isRejectedComment ? TextWrapping.Wrap : TextWrapping.NoWrap,
                    TextTrimming = isRejectedComment ? TextTrimming.None : TextTrimming.CharacterEllipsis
                };

                var cArena = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = req.ArenaZone,
                            FontSize = 12,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        commentBlock
                    }
                };
                var cCost = new TextBlock
                {
                    Text = req.RequestType == "Запрос скидки"
                        ? "Льгота"
                        : req.EstimatedCost > 0 ? ClubLogic.FormatMoney(req.EstimatedCost) : "По тарифу",
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cStatus = CreateRequestStatusBadge(req.Status);

                Grid.SetColumn(cDate, 0);
                Grid.SetColumn(cType, 1);
                Grid.SetColumn(cTarget, 2);
                Grid.SetColumn(cArena, 3);
                Grid.SetColumn(cCost, 4);
                Grid.SetColumn(cStatus, 5);

                rowGrid.Children.Add(cDate);
                rowGrid.Children.Add(cType);
                rowGrid.Children.Add(cTarget);
                rowGrid.Children.Add(cArena);
                rowGrid.Children.Add(cCost);
                rowGrid.Children.Add(cStatus);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clubSearchQuery = searchBox.Text ?? string.Empty;
            PopulateRows();
        };

        filterCombo.SelectionChanged += (_, _) =>
        {
            _requestStatusFilter = filterCombo.SelectedItem?.ToString() ?? "Все";
            PopulateRows();
        };

        btnReqDiscount.Click += (_, _) => OpenDiscountRequestModal();
        btnNewReq.Click += (_, _) => OpenNewRequestModal();

        PopulateRows();
        return grid;
    }

    // вкладка входящих заявок для админа

    private Control BuildAdminRequestsTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 10
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск заявки по клиенту, лошади или снаряжению...",
            Text = _clubSearchQuery
        };
        searchBox.Classes.Add("compact");

        var filterCombo = new ComboBox
        {
            Width = 195,
            ItemsSource = new[] { "Все", "На рассмотрении", "Одобрено", "Отклонено" },
            SelectedItem = _requestStatusFilter
        };
        filterCombo.Classes.Add("compact");

        Grid.SetColumn(searchBox, 0);
        Grid.SetColumn(filterCombo, 1);
        toolbar.Children.Add(searchBox);
        toolbar.Children.Add(filterCombo);

        Grid.SetRow(toolbar, 0);
        grid.Children.Add(toolbar);

        const string cols = "1.25*,130,1.25*,1.1*,100,135,175";
        var header = CreateTableHeader(cols, new[]
        {
            ("Клиент и дата", 0),
            ("Тип заявки", 1),
            ("Объект", 2),
            ("Параметры / Коммент", 3),
            ("Сумма", 4),
            ("Статус", 5),
            ("Решение", 6)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();
            string q = _clubSearchQuery.Trim();

            var filtered = _data.Requests.Where(r =>
            {
                if (_requestStatusFilter != "Все" && r.Status != _requestStatusFilter)
                    return false;
                if (string.IsNullOrEmpty(q))
                    return true;
                return r.RequesterName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || r.TargetName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || r.RequestType.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || r.Comment.Contains(q, StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(r => r.Status == "На рассмотрении" ? 0 : r.Status == "Одобрено" ? 1 : 2)
            .ThenByDescending(r => r.CreatedAt)
            .ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = "Заявок по выбранному фильтру нет.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var req = filtered[idx];
                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var cClient = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = req.RequesterName,
                            FontSize = 13,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = $"На {req.RequestedDateTime:dd.MM.yyyy HH:mm}",
                            FontSize = 11,
                            Foreground = _textMutedBrown
                        }
                    }
                };

                var cType = new TextBlock
                {
                    Text = req.RequestType,
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textMediumBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var cTarget = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = req.TargetName,
                            FontSize = 12,
                            FontWeight = FontWeight.Bold,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = req.ArenaZone,
                            FontSize = 11,
                            Foreground = _textMutedBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };

                bool isRejectedAdminComment = req.Status == "Отклонено" && !string.IsNullOrWhiteSpace(req.Comment);
                bool isAdminApology = isRejectedAdminComment && req.Comment.StartsWith("КСК «Аллюр»", StringComparison.OrdinalIgnoreCase);

                var cInfo = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = req.RequestType == "Тренировка и манеж"
                                ? $"{req.DurationMinutes} мин, {(req.HasTrainer ? "с тренером" : "без тренера")}"
                                : req.RequestType,
                            FontSize = 11,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = string.IsNullOrWhiteSpace(req.Comment) ? "-" : req.Comment,
                            FontSize = 11,
                            FontWeight = isAdminApology ? FontWeight.Medium : FontWeight.Normal,
                            Foreground = isAdminApology ? Brush.Parse("#9F1239") : _textMutedBrown,
                            TextWrapping = isRejectedAdminComment ? TextWrapping.Wrap : TextWrapping.NoWrap,
                            TextTrimming = isRejectedAdminComment ? TextTrimming.None : TextTrimming.CharacterEllipsis
                        }
                    }
                };

                var cCost = new TextBlock
                {
                    Text = req.EstimatedCost > 0 ? ClubLogic.FormatMoney(req.EstimatedCost) : "-",
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var cStatus = CreateRequestStatusBadge(req.Status);

                var actionPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (req.Status == "На рассмотрении")
                {
                    if (req.RequestType == "Бронь денника")
                    {
                        var zootechNote = CreateBadge("Ведение зоотехника", "#EFEBE9", "#6D4C41", "#D7CCC8");
                        ToolTip.SetTip(zootechNote, "Бронирование денников рассматривает только главный берейтор-зоотехник в разделе «Ипподром → Денники и постой»");
                        actionPanel.Children.Add(zootechNote);
                    }
                    else
                    {
                        var btnAccept = new Button { Content = "Принять" };
                        btnAccept.Classes.Add("table-success");
                        btnAccept.Click += (_, _) => ApproveClientRequest(req);

                        var btnReject = new Button { Content = "Отклонить" };
                        btnReject.Classes.Add("table-danger");
                        btnReject.Click += (_, _) =>
                        {
                            if (!Database.UpdateClientRequestStatus(req.Id, "Отклонено", out string err))
                            {
                                ShowToast($"Ошибка БД: {err}");
                                return;
                            }
                            req.Status = "Отклонено";
                            ShowToast($"Заявка от {req.RequesterName} отклонена");
                            ShowClubPage();
                        };

                        actionPanel.Children.Add(btnAccept);
                        actionPanel.Children.Add(btnReject);
                    }
                }
                else
                {
                    actionPanel.Children.Add(new TextBlock
                    {
                        Text = "Обработано",
                        FontSize = 11,
                        Foreground = _textMutedBrown,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                Grid.SetColumn(cClient, 0);
                Grid.SetColumn(cType, 1);
                Grid.SetColumn(cTarget, 2);
                Grid.SetColumn(cInfo, 3);
                Grid.SetColumn(cCost, 4);
                Grid.SetColumn(cStatus, 5);
                Grid.SetColumn(actionPanel, 6);

                rowGrid.Children.Add(cClient);
                rowGrid.Children.Add(cType);
                rowGrid.Children.Add(cTarget);
                rowGrid.Children.Add(cInfo);
                rowGrid.Children.Add(cCost);
                rowGrid.Children.Add(cStatus);
                rowGrid.Children.Add(actionPanel);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clubSearchQuery = searchBox.Text ?? string.Empty;
            PopulateRows();
        };

        filterCombo.SelectionChanged += (_, _) =>
        {
            _requestStatusFilter = filterCombo.SelectedItem?.ToString() ?? "Все";
            PopulateRows();
        };

        PopulateRows();
        return grid;
    }

    private void ApproveClientRequest(ClientRequestItem req)
    {
        if (req.RequestType == "Бронь денника" && !IsZootech)
        {
            ShowToast("Бронирование денников одобряет только главный берейтор-зоотехник");
            return;
        }

        if (req.RequestType != "Бронь денника" && !IsArenaAdmin)
        {
            ShowToast("Одобрение клубных заявок доступно только администратору манежа");
            return;
        }

        string autoDetails = string.Empty;

        if (req.RequestType == "Тренировка и манеж")
        {
            var horse = req.HorseId.HasValue
                ? _data.Horses.FirstOrDefault(h => h.Id == req.HorseId.Value)
                : _data.Horses.FirstOrDefault(h => h.Nickname.Equals(req.TargetName, StringComparison.OrdinalIgnoreCase));

            if (horse == null)
            {
                ShowToast("Выбранная лошадь не найдена в базе");
                return;
            }
            if (!horse.IsReadyForTraining)
            {
                ShowToast($"Лошадь {horse.Nickname} на веткарантине - одобрение невозможно");
                return;
            }

            int usedMin = _data.GetHorseDailyMinutes(horse.Id, req.RequestedDateTime.Date);
            if (usedMin + req.DurationMinutes > 180)
            {
                ShowToast($"У лошади {horse.Nickname} превышен лимит 3 часа в сутки");
                return;
            }

            if (ClubLogic.HasHorseOrderOverlap(_data.Orders, horse.Id, horse.Nickname, req.RequestedDateTime, req.DurationMinutes))
            {
                ShowToast($"Лошадь {horse.Nickname} уже занята на {req.RequestedDateTime:HH:mm} — одобрение невозможно");
                return;
            }

            var rider = Database.EnsureRiderExists(_data, req.RequesterName, out string riderErr);
            if (!string.IsNullOrEmpty(riderErr))
            {
                ShowToast($"Ошибка БД: {riderErr}");
                return;
            }

            decimal total = ClubLogic.CalculateSessionCost(req.DurationMinutes, req.HasTrainer, rider.DiscountRate);
            int seq = _data.NextOrderSequence++;
            int newId = _data.Orders.Count + 1;

            var order = new RidingOrder
            {
                Id = newId,
                OrderNum = ClubLogic.FormatOrderNumber(DateTime.Now.Year, seq),
                UserId = _data.CurrentUser.Id,
                ClubRiderId = rider.Id,
                RiderName = rider.FullName,
                RiderDiscount = rider.DiscountRate,
                OrderDate = req.RequestedDateTime,
                TotalPrice = total,
                Status = ClubLogic.OrderStatuses.Booked,
                ArenaZone = req.ArenaZone,
                Items =
                {
                    new RidingSessionItem
                    {
                        Id = newId,
                        OrderId = newId,
                        HorseId = horse.Id,
                        HorseName = horse.Nickname,
                        SessionDateTime = req.RequestedDateTime,
                        DurationMinutes = req.DurationMinutes,
                        HasTrainer = req.HasTrainer,
                        ItemCost = total
                    }
                }
            };

            if (!Database.AddOrder(order, out string orderErr))
            {
                ShowToast($"Ошибка БД: {orderErr}");
                return;
            }

            _data.Orders.Insert(0, order);

            var bookedCodes = ClubLogic.AutoAssignEquipment(_data.Equipment, req.EquipmentCode, req.RequesterName, order.OrderNum);
            foreach (var code in bookedCodes)
            {
                var eq = _data.Equipment.FirstOrDefault(e => e.InventoryCode == code);
                if (eq != null)
                    Database.UpdateEquipmentStatus(eq, out _);
            }

            autoDetails = bookedCodes.Count > 0
                ? $" | Заказ {order.OrderNum} + автобронь снаряжения: {string.Join(", ", bookedCodes)}"
                : $" | Заказ {order.OrderNum} создан автоматически";
        }
        else if (req.RequestType == "Аренда снаряжения")
        {
            var equip = _data.Equipment.FirstOrDefault(e =>
                req.TargetName.StartsWith(e.InventoryCode, StringComparison.OrdinalIgnoreCase)
                || req.TargetName.Contains(e.Name, StringComparison.OrdinalIgnoreCase));

            if (equip == null)
            {
                ShowToast($"Снаряжение по заявке ({req.TargetName}) не найдено");
                return;
            }

            if (equip.Status != "Свободно")
            {
                ShowToast($"Снаряжение {equip.InventoryCode} уже имеет статус «{equip.Status}» — выдача невозможна");
                return;
            }

            var activeOrder = _data.Orders.FirstOrDefault(o =>
                !ClubLogic.IsClosedStatus(o.Status)
                && o.RiderName.Equals(req.RequesterName, StringComparison.OrdinalIgnoreCase));

            equip.Status = "В аренде";
            equip.RentedByRider = req.RequesterName;
            equip.OrderNum = activeOrder?.OrderNum ?? "Аренда по заявке";
            Database.UpdateEquipmentStatus(equip, out _);
            autoDetails = $" | {equip.InventoryCode} автоматически выдан в аренду";
        }
        else if (req.RequestType == "Бронь денника")
        {
            var stall = _data.Stalls.FirstOrDefault(s =>
                req.TargetName.StartsWith(s.StallCode, StringComparison.OrdinalIgnoreCase));

            if (stall == null)
            {
                ShowToast($"Денник по заявке ({req.TargetName}) не найден");
                return;
            }

            if (stall.Status != "Свободен")
            {
                ShowToast($"Денник {stall.StallCode} уже имеет статус «{stall.Status}» — бронь невозможна");
                return;
            }

            stall.Status = "Забронирован";
            stall.OwnerOrBoardingType = req.RequesterName;
            stall.HorseName = string.IsNullOrWhiteSpace(req.Comment) ? "Бронь клиента" : req.Comment;
            stall.BreedName = "По заявке";
            stall.ReservedUntil = $"с {req.RequestedDateTime:dd.MM.yyyy}";
            if (!Database.UpdateStall(stall, out string stallErr))
            {
                ShowToast($"Ошибка обновления денника в БД: {stallErr}");
                return;
            }

            autoDetails = $" | Денник {stall.StallCode} забронирован";
        }
        else if (req.RequestType == "Запрос скидки")
        {
            var rider = Database.EnsureRiderExists(_data, req.RequesterName, out string riderErr);
            if (!string.IsNullOrEmpty(riderErr))
            {
                ShowToast($"Ошибка БД: {riderErr}");
                return;
            }

            string targetSkill = string.IsNullOrWhiteSpace(req.TargetName) ? "Любитель" : req.TargetName;
            decimal newDiscount = ClubLogic.GetDiscountForSkill(targetSkill);
            string? phone = string.IsNullOrWhiteSpace(req.EquipmentCode) ? null : req.EquipmentCode.Trim();

            if (!Database.UpdateRiderDiscount(rider.Id, targetSkill, newDiscount, phone, out string updErr))
            {
                ShowToast($"Ошибка обновления скидки в БД: {updErr}");
                return;
            }

            rider.SkillLevel = targetSkill;
            rider.DiscountRate = newDiscount;
            rider.MembershipName = ClubLogic.GetMembershipLabel(newDiscount);
            if (!string.IsNullOrWhiteSpace(phone))
                rider.Phone = phone;

            autoDetails = $" | Присвоен уровень «{targetSkill}» (скидка {newDiscount:0}%)";
        }

        if (!Database.UpdateClientRequestStatus(req.Id, "Одобрено", out string err))
        {
            ShowToast($"Ошибка БД: {err}");
            return;
        }

        req.Status = "Одобрено";
        int autoRejected = AutoRejectConflictingRequests(req);
        if (req.RequestType == "Тренировка и манеж"
            && string.Equals(req.EquipmentCode, "AUTO", StringComparison.OrdinalIgnoreCase)
            && autoDetails.Contains("автобронь снаряжения: "))
        {
            string codesPart = autoDetails.Split("автобронь снаряжения: ").Last();
            foreach (var code in codesPart.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                autoRejected += AutoRejectConflictingRequests(new ClientRequestItem
                {
                    Id = req.Id,
                    RequestType = "Аренда снаряжения",
                    EquipmentCode = code,
                    TargetName = code
                });
            }
        }
        string conflictNote = autoRejected > 0
            ? $" | Автоотказ по конфликту: {autoRejected}"
            : string.Empty;

        ShowToast($"Заявка от {req.RequesterName} одобрена{autoDetails}{conflictNote}");
        if (IsZootech)
            ShowHippodromePage();
        else
            ShowClubPage();
    }

    private int AutoRejectConflictingRequests(ClientRequestItem approvedOrDirectBooking)
    {
        var conflicts = ClubLogic.FindConflictingPendingRequests(_data.Requests, approvedOrDirectBooking);
        int rejectedCount = 0;

        foreach (var (conflict, apology) in conflicts)
        {
            if (!Database.UpdateClientRequestStatus(conflict.Id, "Отклонено", out _, apology))
                continue;

            conflict.Status = "Отклонено";
            conflict.Comment = apology;
            rejectedCount++;
        }

        return rejectedCount;
    }

    private void OpenDiscountRequestModal()
    {
        var myRider = _data.FindRiderByName(_data.CurrentUser.FullName);
        decimal currentDiscount = myRider?.DiscountRate ?? 0m;
        string currentSkill = myRider?.SkillLevel ?? "Начинающий";

        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            "Запрос скидки / льготного уровня",
            $"Текущий статус: {currentSkill} (скидка {currentDiscount:0}%). После одобрения администратором скидка применится ко всем новым заявкам."));

        var options = new[]
        {
            ("Любитель", "Любитель — скидка 5% (Клубный базовый)"),
            ("Опытный всадник", "Опытный всадник — скидка 10%"),
            ("Спортсмен (конкур)", "Спортсмен (конкур) — скидка 15%"),
            ("Льготный / Безлимит", "Льготный / Безлимит — скидка 20% (студентам, многодетным, членам сборной)")
        };

        var levelCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = options.Select(o => o.Item2).ToArray(),
            SelectedIndex = 0
        };
        levelCombo.Classes.Add("compact");

        var phoneInput = new TextBox
        {
            Text = myRider?.Phone ?? string.Empty,
            PlaceholderText = "+7 (900) 000-00-00 (необязательно)"
        };
        phoneInput.Classes.Add("compact");

        var reasonInput = new TextBox
        {
            PlaceholderText = "Укажите основание: спорт. разряд, стаж, социальная льгота..."
        };
        reasonInput.Classes.Add("compact");

        var btnSend = new Button { Content = "Отправить запрос администратору" };
        btnSend.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSend.Click += (_, _) =>
        {
            string reason = (reasonInput.Text ?? string.Empty).Trim();
            if (reason.Length < 4)
            {
                ShowPopupError(reasonInput, "Укажите краткое основание для скидки / льготы");
                return;
            }

            var chosen = options[Math.Clamp(levelCombo.SelectedIndex, 0, options.Length - 1)];
            decimal discount = ClubLogic.GetDiscountForSkill(chosen.Item1);

            var req = new ClientRequestItem
            {
                Id = 0,
                UserId = _data.CurrentUser.Id,
                RequesterName = _data.CurrentUser.FullName,
                RequestType = "Запрос скидки",
                TargetName = chosen.Item1,
                HorseId = null,
                ArenaZone = $"Скидка {discount:0}%",
                DurationMinutes = 0,
                HasTrainer = false,
                RequestedDateTime = DateTime.Now,
                EstimatedCost = 0m,
                Comment = reason,
                EquipmentCode = (phoneInput.Text ?? string.Empty).Trim(),
                Status = "На рассмотрении",
                CreatedAt = DateTime.Now
            };

            var duplicate = ClubLogic.FindDuplicatePendingRequest(_data.Requests, req);
            if (duplicate != null)
            {
                ShowPopupError(reasonInput, $"У вас уже есть активный запрос скидки («{duplicate.TargetName}»)");
                ShowToast("Повторная отправка запроса на скидку заблокирована");
                return;
            }

            req.Id = _data.NextRequestId++;

            if (!Database.AddClientRequest(req, out string err))
            {
                ShowToast($"Ошибка БД: {err}");
                return;
            }

            _data.Requests.Insert(0, req);
            CloseModal();
            ShowToast("Запрос на скидку отправлен администратору манежа");
            ShowClubPage();
        };

        box.Children.Add(CreateFormField("Запрашиваемый уровень / льгота", levelCombo));
        box.Children.Add(CreateFormField("Контактный телефон", phoneInput));
        box.Children.Add(CreateFormField("Основание / комментарий", reasonInput));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSend }
        });

        ShowModal(box);
    }

    private void OpenNewRequestModal(HorseItem? preselectedHorse = null)
    {
        var readyHorses = _data.Horses.Where(h => h.IsReadyForTraining).ToList();
        if (readyHorses.Count == 0)
        {
            ShowToast("Сейчас нет лошадей с ветеринарным допуском");
            return;
        }

        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            "Заявка на тренировку и манеж",
            "После одобрения администратором манеж и выбранное снаряжение бронируются автоматически"));

        var (horseSelector, horseCombo) = CreateSearchableComboBox(
            readyHorses,
            h => $"{h.Nickname} {h.BreedName} {h.SuitColor} {h.PassportChipCode}",
            "Поиск по кличке (Фаво...)...",
            preselectedHorse);

        var arenaCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "Конкурный манеж", "Крытый манеж 1", "Учебный манеж", "Открытый плац" },
            SelectedIndex = 0
        };
        arenaCombo.Classes.Add("compact");

        var durationCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "45 мин (1 акад. час)", "90 мин (2 акад. часа)", "135 мин (3 акад. часа)" },
            SelectedIndex = 0
        };
        durationCombo.Classes.Add("compact");

        var timeInput = new TextBox
        {
            Text = DateTime.Now.AddHours(1).ToString("HH:00"),
            PlaceholderText = "Например 16:00"
        };
        timeInput.Classes.Add("compact");

        var chkTrainer = new CheckBox
        {
            Content = "Нужен тренер по конкуру (+1 000 руб.)",
            IsChecked = true,
            Foreground = _textDarkBrown,
            FontSize = 13
        };

        var freeEquip = _data.Equipment.Where(e => e.Status == "Свободно").ToList();
        var equipOptions = new System.Collections.Generic.List<EquipChoiceOption>
        {
            new() { Code = string.Empty, Label = "Без доп. снаряжения" },
            new() { Code = "AUTO", Label = "Автоподбор комплекта (свободный шлем + седло)" }
        };
        foreach (var eq in freeEquip)
        {
            equipOptions.Add(new EquipChoiceOption
            {
                Code = eq.InventoryCode,
                Label = $"{eq.InventoryCode} {eq.Name} ({eq.PricePerHour:0} руб./ч)",
                Equipment = eq
            });
        }

        var (equipSelector, equipCombo) = CreateSearchableComboBox(
            equipOptions,
            o => o.Label,
            "Поиск снаряжения (Шлем, EQ...)...",
            equipOptions[0]);

        var commentInput = new TextBox
        {
            PlaceholderText = "Пожелания по занятию (необязательно)"
        };
        commentInput.Classes.Add("compact");

        var horseStatusNote = new TextBlock
        {
            FontSize = 12,
            Foreground = _textMediumBrown,
            TextWrapping = TextWrapping.Wrap
        };

        var costPreview = new TextBlock
        {
            FontSize = 15,
            FontWeight = FontWeight.Bold,
            Foreground = _accentOrange
        };

        int SelectedMinutes() => durationCombo.SelectedIndex switch
        {
            1 => 90,
            2 => 135,
            _ => 45
        };

        decimal SelectedEquipmentCost()
        {
            if (equipCombo.SelectedItem is not EquipChoiceOption choice || string.IsNullOrEmpty(choice.Code))
                return 0m;

            decimal hours = SelectedMinutes() / 45m;
            if (choice.Code == "AUTO")
            {
                decimal hRate = freeEquip.FirstOrDefault(e => e.Category == "Шлем")?.PricePerHour ?? 0m;
                decimal sRate = freeEquip.FirstOrDefault(e => e.Category == "Седло")?.PricePerHour ?? 0m;
                return (hRate + sRate) * hours;
            }

            return choice.Equipment != null ? choice.Equipment.PricePerHour * hours : 0m;
        }

        string SelectedEquipmentCode() =>
            equipCombo.SelectedItem is EquipChoiceOption choice ? choice.Code : string.Empty;

        decimal clientDiscount = _data.GetRiderDiscount(_data.CurrentUser.FullName);

        void RefreshCost()
        {
            int minutes = SelectedMinutes();
            decimal trainingCost = ClubLogic.CalculateSessionCost(minutes, chkTrainer.IsChecked == true, clientDiscount);
            decimal eqCost = SelectedEquipmentCost();
            string discTag = clientDiscount > 0 ? $" (скидка {clientDiscount:0}%)" : string.Empty;
            costPreview.Text = eqCost > 0
                ? $"Предварительно{discTag}: {ClubLogic.FormatMoney(trainingCost)} + снаряжение {ClubLogic.FormatMoney(eqCost)}"
                : $"Предварительная стоимость{discTag}: {ClubLogic.FormatMoney(trainingCost)}";

            if (horseCombo.SelectedItem is HorseItem horse)
            {
                int usedMin = _data.GetHorseDailyMinutes(horse.Id, DateTime.Today);
                bool exceeds = usedMin + minutes > 180;
                horseStatusNote.Text = exceeds
                    ? $"Нагрузка лошади сегодня: {usedMin / 60.0:0.0} / 3.0 ч — превышение суточного лимита! Выберите другую лошадь или длительность"
                    : $"Нагрузка лошади сегодня: {usedMin / 60.0:0.0} / 3.0 ч (доступно {Math.Max(0, 180 - usedMin)} мин)";
                horseStatusNote.Foreground = !horse.IsReadyForTraining || exceeds
                    ? Brush.Parse("#C62828")
                    : _textMediumBrown;
            }
            else
            {
                horseStatusNote.Text = "Лошадь не выбрана — измените строку поиска";
                horseStatusNote.Foreground = Brush.Parse("#C62828");
            }
        }

        horseCombo.SelectionChanged += (_, _) => RefreshCost();
        durationCombo.SelectionChanged += (_, _) => RefreshCost();
        chkTrainer.IsCheckedChanged += (_, _) => RefreshCost();
        equipCombo.SelectionChanged += (_, _) => RefreshCost();
        RefreshCost();

        var formRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 12
        };
        var leftField = CreateFormField("Длительность", durationCombo);
        var rightField = CreateFormField("Желаемое время (сегодня)", timeInput);
        Grid.SetColumn(leftField, 0);
        Grid.SetColumn(rightField, 1);
        formRow.Children.Add(leftField);
        formRow.Children.Add(rightField);

        var btnSend = new Button { Content = "Отправить заявку админу" };
        btnSend.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSend.Click += (_, _) =>
        {
            if (horseCombo.SelectedItem is not HorseItem horse)
            {
                ShowPopupError(horseCombo, "Лошадь не выбрана — измените строку поиска");
                return;
            }

            if (equipCombo.SelectedItem == null)
            {
                ShowPopupError(equipCombo, "Снаряжение не найдено — измените или очистите поиск");
                return;
            }

            if (!horse.IsReadyForTraining)
            {
                ShowPopupError(horseCombo, "Лошадь на веткарантине!");
                return;
            }

            if (!ClubLogic.TryParseSessionTime(timeInput.Text, out var parsed))
            {
                ShowPopupError(timeInput, "Укажите время ЧЧ:ММ (07:00–22:00)");
                return;
            }

            DateTime dt = DateTime.Today.Add(parsed);
            int minutes = SelectedMinutes();
            int usedMin = _data.GetHorseDailyMinutes(horse.Id, dt.Date);
            if (usedMin + minutes > 180)
            {
                ShowPopupError(horseCombo, $"Лимит 3 ч/сутки превышен (занято {usedMin} мин)!");
                return;
            }

            bool hasTrainer = chkTrainer.IsChecked == true;
            decimal cost = ClubLogic.CalculateSessionCost(minutes, hasTrainer, clientDiscount);
            string eqCode = SelectedEquipmentCode();
            string baseComment = (commentInput.Text ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(eqCode) && string.IsNullOrEmpty(baseComment))
                baseComment = eqCode == "AUTO" ? "С автоподбором комплекта снаряжения" : $"Со снаряжением {eqCode}";

            var req = new ClientRequestItem
            {
                Id = 0,
                UserId = _data.CurrentUser.Id,
                RequesterName = _data.CurrentUser.FullName,
                RequestType = "Тренировка и манеж",
                TargetName = horse.Nickname,
                HorseId = horse.Id,
                ArenaZone = arenaCombo.SelectedItem?.ToString() ?? "Конкурный манеж",
                DurationMinutes = minutes,
                HasTrainer = hasTrainer,
                RequestedDateTime = dt,
                EstimatedCost = cost,
                Comment = baseComment,
                EquipmentCode = eqCode,
                Status = "На рассмотрении",
                CreatedAt = DateTime.Now
            };

            var duplicate = ClubLogic.FindDuplicatePendingRequest(_data.Requests, req);
            if (duplicate != null)
            {
                ShowPopupError(timeInput, $"У вас уже есть заявка на «{horse.Nickname}» ({duplicate.RequestedDateTime:HH:mm})");
                ShowToast("Нельзя повторно отправить заявку на ту же лошадь и время");
                return;
            }

            if (ClubLogic.HasHorseOrderOverlap(_data.Orders, horse.Id, horse.Nickname, dt, minutes))
            {
                ShowPopupError(timeInput, $"Лошадь «{horse.Nickname}» уже забронирована на это время");
                ShowToast($"Извините, лошадь «{horse.Nickname}» уже занята в {dt:HH:mm}");
                return;
            }

            req.Id = _data.NextRequestId++;

            if (!Database.AddClientRequest(req, out string err))
            {
                ShowToast($"Ошибка отправки: {err}");
                return;
            }

            _data.Requests.Insert(0, req);
            CloseModal();
            ShowToast("Заявка отправлена администратору");
            ShowClubPage();
        };

        box.Children.Add(CreateFormField("Выберите лошадь", horseSelector));
        box.Children.Add(CreateFormField("Манеж / Зона", arenaCombo));
        box.Children.Add(formRow);
        box.Children.Add(chkTrainer);
        box.Children.Add(CreateFormField("Снаряжение (автобронь при одобрении)", equipSelector));
        box.Children.Add(CreateFormField("Комментарий", commentInput));
        box.Children.Add(horseStatusNote);
        box.Children.Add(costPreview);
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSend }
        });

        ShowModal(box);
    }

    private void OpenEquipmentRequestModal(EquipmentRentalItem item)
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            $"Заявка на снаряжение: {item.Name}",
            $"Инв. N {item.InventoryCode}, размер {item.Size}, тариф {item.PricePerHour:0} руб./час"));

        var timeInput = new TextBox
        {
            Text = DateTime.Now.AddHours(1).ToString("HH:00"),
            PlaceholderText = "Например 16:00"
        };
        timeInput.Classes.Add("compact");

        var commentInput = new TextBox
        {
            PlaceholderText = "На сколько часов или к какому занятию"
        };
        commentInput.Classes.Add("compact");

        var btnSend = new Button { Content = "Отправить запрос" };
        btnSend.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSend.Click += (_, _) =>
        {
            if (!ClubLogic.TryParseSessionTime(timeInput.Text, out var parsed))
            {
                ShowPopupError(timeInput, "Укажите время ЧЧ:ММ (07:00–22:00)");
                return;
            }

            DateTime dt = DateTime.Today.Add(parsed);

            var req = new ClientRequestItem
            {
                Id = 0,
                UserId = _data.CurrentUser.Id,
                RequesterName = _data.CurrentUser.FullName,
                RequestType = "Аренда снаряжения",
                TargetName = $"{item.InventoryCode} {item.Name}",
                HorseId = null,
                ArenaZone = "Склад амуниции",
                DurationMinutes = 45,
                HasTrainer = false,
                RequestedDateTime = dt,
                EstimatedCost = item.PricePerHour,
                Comment = string.IsNullOrWhiteSpace(commentInput.Text) ? $"Размер {item.Size}" : commentInput.Text.Trim(),
                EquipmentCode = item.InventoryCode,
                Status = "На рассмотрении",
                CreatedAt = DateTime.Now
            };

            var duplicate = ClubLogic.FindDuplicatePendingRequest(_data.Requests, req);
            if (duplicate != null)
            {
                ShowPopupError(timeInput, $"Вы уже отправили заявку на {item.InventoryCode}");
                ShowToast("Повторная заявка на одно и то же снаряжение не допускается");
                return;
            }

            req.Id = _data.NextRequestId++;

            if (!Database.AddClientRequest(req, out string err))
            {
                ShowToast($"Ошибка БД: {err}");
                return;
            }

            _data.Requests.Insert(0, req);
            CloseModal();
            ShowToast("Запрос на аренду снаряжения отправлен");
            ShowClubPage();
        };

        box.Children.Add(CreateFormField("К какому времени подготовить", timeInput));
        box.Children.Add(CreateFormField("Комментарий", commentInput));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSend }
        });

        ShowModal(box);
    }

    // вкладка пользователей и ролей

    private Control BuildAdminUsersTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск пользователя по ФИО, логину или роли...",
            Text = _clubSearchQuery
        };
        searchBox.Classes.Add("compact");
        Grid.SetRow(searchBox, 0);
        grid.Children.Add(searchBox);

        const string cols = "1.35*,0.95*,1.25*,1.35*,235";
        var header = CreateTableHeader(cols, new[]
        {
            ("ФИО пользователя", 0),
            ("Логин", 1),
            ("Текущая роль", 2),
            ("Назначить роль", 3),
            ("Действия", 4)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();
            string q = _clubSearchQuery.Trim();

            var filtered = _data.Users.Where(u =>
                string.IsNullOrEmpty(q)
                || u.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || u.Login.Contains(q, StringComparison.OrdinalIgnoreCase)
                || u.RoleName.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = "Пользователи не найдены.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var user = filtered[idx];
                bool isSelf = user.Id == _data.CurrentUser.Id;

                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var cName = new TextBlock
                {
                    Text = isSelf ? $"{user.FullName} (Вы)" : user.FullName,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var cLogin = new TextBlock
                {
                    Text = $"@{user.Login}",
                    FontSize = 12,
                    Foreground = _textMediumBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var roleBadge = user.RoleId switch
                {
                    1 => CreateBadge(user.RoleName, "#EFEBE9", "#4E342E", "#BCAAA4"),
                    2 => CreateBadge(user.RoleName, "#FFF3E0", "#E65100", "#FFCC80"),
                    _ => CreateBadge(user.RoleName, "#E8F5E9", "#2E7D32", "#A5D6A7")
                };

                var roleOptions = new[]
                {
                    "Клиент",
                    "Администратор манежа",
                    "Главный берейтор-зоотехник"
                };

                var roleCombo = new ComboBox
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    ItemsSource = roleOptions,
                    SelectedIndex = user.RoleId switch
                    {
                        2 => 1,
                        1 => 2,
                        _ => 0
                    },
                    IsEnabled = !isSelf
                };
                roleCombo.Classes.Add("compact");

                var actionPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (!isSelf)
                {
                    var btnSaveRole = new Button { Content = "Назначить" };
                    btnSaveRole.Classes.Add("table-btn");
                    btnSaveRole.Click += (_, _) =>
                    {
                        int newRoleId = roleCombo.SelectedIndex switch
                        {
                            1 => 2,
                            2 => 1,
                            _ => 3
                        };
                        string newRoleName = roleOptions[roleCombo.SelectedIndex];

                        if (!Database.UpdateUserRole(user.Id, newRoleId, out string err))
                        {
                            ShowToast($"Ошибка БД: {err}");
                            return;
                        }

                        user.RoleId = newRoleId;
                        user.RoleName = newRoleName;
                        ShowToast($"{user.FullName}: назначена роль '{newRoleName}'");
                        ShowClubPage();
                    };
                    actionPanel.Children.Add(btnSaveRole);
                }

                var btnEditCreds = new Button { Content = "Логин / Пароль" };
                btnEditCreds.Classes.Add("table-secondary");
                btnEditCreds.Click += (_, _) => OpenEditUserCredentialsModal(user);
                actionPanel.Children.Add(btnEditCreds);

                Grid.SetColumn(cName, 0);
                Grid.SetColumn(cLogin, 1);
                Grid.SetColumn(roleBadge, 2);
                Grid.SetColumn(roleCombo, 3);
                Grid.SetColumn(actionPanel, 4);

                rowGrid.Children.Add(cName);
                rowGrid.Children.Add(cLogin);
                rowGrid.Children.Add(roleBadge);
                rowGrid.Children.Add(roleCombo);
                rowGrid.Children.Add(actionPanel);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clubSearchQuery = searchBox.Text ?? string.Empty;
            PopulateRows();
        };

        PopulateRows();
        return grid;
    }

    private void OpenEditUserCredentialsModal(ManagedUserItem user)
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            $"Учетные данные: {user.FullName}",
            $"Роль: {user.RoleName}. Оставьте пароль пустым, чтобы изменить только логин."));

        var txtLogin = new TextBox
        {
            Text = user.Login,
            PlaceholderText = "Минимум 4 символа..."
        };
        txtLogin.Classes.Add("compact");

        var txtPassword = new TextBox
        {
            PlaceholderText = "Новый пароль (минимум 6 символов)...",
            PasswordChar = '•'
        };
        txtPassword.Classes.Add("compact");

        var btnSave = new Button { Content = "Сохранить" };
        btnSave.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSave.Click += (_, _) =>
        {
            string newLogin = (txtLogin.Text ?? string.Empty).Trim();
            string newPass = txtPassword.Text ?? string.Empty;

            if (newLogin.Length < 4)
            {
                ShowPopupError(txtLogin, "Логин должен быть не менее 4 символов");
                return;
            }
            if (!string.IsNullOrEmpty(newPass) && newPass.Length < 6)
            {
                ShowPopupError(txtPassword, "Пароль должен быть не менее 6 символов");
                return;
            }

            if (_data.Users.Any(u => u.Id != user.Id && u.Login.Equals(newLogin, StringComparison.OrdinalIgnoreCase)))
            {
                ShowPopupError(txtLogin, "Такой логин уже занят");
                return;
            }

            string? passToSave = string.IsNullOrWhiteSpace(newPass) ? null : newPass;
            if (!Database.UpdateUserCredentials(user.Id, newLogin, passToSave, out string err))
            {
                ShowToast($"Ошибка БД: {err}");
                return;
            }

            user.Login = newLogin;
            if (passToSave != null)
                user.OfflinePasswordHash = Database.HashPassword(passToSave);

            if (user.Id == _data.CurrentUser.Id)
            {
                _data.CurrentUser.Login = newLogin;
                UpdateProfilePanel();
            }

            CloseModal();
            ShowToast(passToSave != null
                ? $"{user.FullName}: обновлены логин и пароль"
                : $"{user.FullName}: логин обновлен на @{newLogin}");
            ShowClubPage();
        };

        box.Children.Add(CreateFormField("Логин", txtLogin));
        box.Children.Add(CreateFormField("Новый пароль (необязательно)", txtPassword));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSave }
        });

        ShowModal(box);
    }

    // вкладка манежа и тренировок

    private Control BuildClubArenaTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var toolbar = new Grid
        {
            ColumnDefinitions = IsArenaAdmin
                ? new ColumnDefinitions("*,Auto,Auto")
                : new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 10
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск по N документа, всаднику или лошади...",
            Text = _clubSearchQuery
        };
        searchBox.Classes.Add("compact");

        var filterCombo = new ComboBox
        {
            Width = 220,
            ItemsSource = new[]
            {
                "Все",
                ClubLogic.OrderStatuses.Booked,
                ClubLogic.OrderStatuses.Saddled,
                ClubLogic.OrderStatuses.InArena,
                ClubLogic.OrderStatuses.Completed,
                ClubLogic.OrderStatuses.CancelledVet
            },
            SelectedItem = _clubStatusFilter
        };
        filterCombo.Classes.Add("compact");

        Grid.SetColumn(searchBox, 0);
        Grid.SetColumn(filterCombo, 1);
        toolbar.Children.Add(searchBox);
        toolbar.Children.Add(filterCombo);

        if (IsArenaAdmin)
        {
            var btnNewOrder = new Button { Content = "+ Записать на тренировку" };
            btnNewOrder.Classes.Add("compact");
            btnNewOrder.Click += (_, _) => OpenNewOrderModal();
            Grid.SetColumn(btnNewOrder, 2);
            toolbar.Children.Add(btnNewOrder);
        }

        Grid.SetRow(toolbar, 0);
        grid.Children.Add(toolbar);

        const string cols = "165,1.25*,1.2*,85,105,165,260";
        var header = CreateTableHeader(cols, new[]
        {
            ("N Документа", 0),
            ("Всадник", 1),
            ("Лошадь и манеж", 2),
            ("Время", 3),
            ("Сумма", 4),
            ("Статус", 5),
            ("Действия", 6)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();
            string q = _clubSearchQuery.Trim();

            var filtered = _data.Orders.Where(o =>
            {
                if (IsClient && !o.RiderName.Equals(_data.CurrentUser.FullName, StringComparison.OrdinalIgnoreCase))
                    return false;
                if (_clubStatusFilter != "Все" && o.Status != _clubStatusFilter)
                    return false;
                if (string.IsNullOrEmpty(q))
                    return true;
                string horseNames = string.Join(" ", o.Items.Select(i => i.HorseName));
                return o.OrderNum.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || o.RiderName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || o.ArenaZone.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || horseNames.Contains(q, StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(o => ClubLogic.IsClosedStatus(o.Status) ? 1 : 0)
            .ThenByDescending(o => o.OrderDate)
            .ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = IsClient
                        ? "Подтвержденных занятий пока нет. Отправьте заявку во вкладке «Мои заявки»."
                        : "Записи по выбранному фильтру не найдены.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var order = filtered[idx];
                var firstItem = order.Items.FirstOrDefault();
                var horse = firstItem != null
                    ? _data.Horses.FirstOrDefault(h => h.Id == firstItem.HorseId)
                    : null;

                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var colDoc = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = order.OrderNum,
                            FontSize = 12,
                            FontWeight = FontWeight.Bold,
                            Foreground = _textDarkBrown
                        },
                        new TextBlock
                        {
                            Text = order.OrderDate.ToString("dd.MM.yyyy HH:mm"),
                            FontSize = 11,
                            Foreground = _textMutedBrown
                        }
                    }
                };

                var colRider = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = order.RiderName,
                            FontSize = 13,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = order.RiderDiscount > 0 ? $"Скидка всадника: {order.RiderDiscount:0}%" : "Без льготной скидки",
                            FontSize = 11,
                            Foreground = _textMutedBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };

                string horseName = firstItem?.HorseName ?? "-";
                string vetNote = horse != null && !horse.IsReadyForTraining ? " (веткарантин)" : "";
                string trainerLabel = firstItem is { HasTrainer: true } ? "с тренером" : "самостоятельно";
                var colHorse = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = $"{horseName}{vetNote}",
                            FontSize = 13,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = horse != null && !horse.IsReadyForTraining ? Brush.Parse("#C62828") : _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = $"{order.ArenaZone}, {trainerLabel}",
                            FontSize = 11,
                            Foreground = _textMediumBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };

                var colDuration = new TextBlock
                {
                    Text = firstItem != null ? $"{firstItem.DurationMinutes} мин" : "45 мин",
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var colPrice = new TextBlock
                {
                    Text = ClubLogic.FormatMoney(order.TotalPrice),
                    FontSize = 13,
                    FontWeight = FontWeight.Bold,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var colStatus = CreateOrderStatusBadge(order.Status);

                var actions = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 5,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (IsArenaAdmin)
                {
                    string? nextLabel = ClubLogic.GetNextButtonLabel(order.Status);
                    string? nextStatus = ClubLogic.GetNextPrimaryStatus(order.Status);
                    if (nextLabel != null && nextStatus != null)
                    {
                        var btnNext = new Button { Content = nextLabel };
                        btnNext.Classes.Add("table-btn");
                        btnNext.Click += (_, _) =>
                        {
                            bool ready = horse?.IsReadyForTraining ?? true;
                            try
                            {
                                ClubLogic.TransitionOrderStatus(order, nextStatus, ready);
                                if (ClubLogic.IsClosedStatus(order.Status))
                                {
                                    foreach (var released in ClubLogic.ReleaseOrderEquipment(_data.Equipment, order.OrderNum))
                                        Database.UpdateEquipmentStatus(released, out _);
                                }
                                if (!Database.UpdateOrderStatus(order, out string dbErr))
                                    ShowToast($"Ошибка БД: {dbErr}");
                                else
                                    ShowToast($"{order.OrderNum}: статус изменен на '{order.Status}'");
                                ShowClubPage();
                            }
                            catch (InvalidOperationException ex)
                            {
                                ShowToast(ex.Message);
                            }
                        };
                        actions.Children.Add(btnNext);
                    }

                    if (!ClubLogic.IsClosedStatus(order.Status))
                    {
                        var btnCancel = new Button { Content = "Отмена" };
                        btnCancel.Classes.Add("table-danger");
                        ToolTip.SetTip(btnCancel, "Отменить по ветеринарным показаниям");
                        btnCancel.Click += (_, _) => OpenCancelOrderModal(order);
                        actions.Children.Add(btnCancel);
                    }
                }

                var btnSheet = new Button { Content = "Лист" };
                btnSheet.Classes.Add("table-secondary");
                ToolTip.SetTip(btnSheet, "Маршрутный лист и акт проверки (SHA256)");
                btnSheet.Click += (_, _) => OpenRouteSheetModal(order);
                actions.Children.Add(btnSheet);

                if (IsArenaAdmin && order.Status != ClubLogic.OrderStatuses.CancelledVet)
                {
                    var btnPen = new Button { Content = "Штраф" };
                    btnPen.Classes.Add("table-danger");
                    ToolTip.SetTip(btnPen, "Оформить штраф по тренировке (переработка, нарушение ТБ, порча)");
                    btnPen.Click += (_, _) => OpenIssuePenaltyModal(
                        "Администратор манежа",
                        order.RiderName,
                        $"{order.OrderNum} ({horseName})",
                        "Задержка / переработка времени");
                    actions.Children.Add(btnPen);
                }

                Grid.SetColumn(colDoc, 0);
                Grid.SetColumn(colRider, 1);
                Grid.SetColumn(colHorse, 2);
                Grid.SetColumn(colDuration, 3);
                Grid.SetColumn(colPrice, 4);
                Grid.SetColumn(colStatus, 5);
                Grid.SetColumn(actions, 6);

                rowGrid.Children.Add(colDoc);
                rowGrid.Children.Add(colRider);
                rowGrid.Children.Add(colHorse);
                rowGrid.Children.Add(colDuration);
                rowGrid.Children.Add(colPrice);
                rowGrid.Children.Add(colStatus);
                rowGrid.Children.Add(actions);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clubSearchQuery = searchBox.Text ?? string.Empty;
            PopulateRows();
        };

        filterCombo.SelectionChanged += (_, _) =>
        {
            _clubStatusFilter = filterCombo.SelectedItem?.ToString() ?? "Все";
            PopulateRows();
        };

        PopulateRows();
        return grid;
    }

    private void OpenNewOrderModal()
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            "Новая запись в манеж",
            "Расчет: (мин / 45) * 1500 руб. + тренер 1000 руб. - скидка всадника"));

        var (riderSelector, riderCombo) = CreateSearchableComboBox(
            _data.Riders,
            r => $"{r.FullName} {r.Phone} {r.SkillLevel}",
            "Поиск по ФИО, тел...");

        var (horseSelector, horseCombo) = CreateSearchableComboBox(
            _data.Horses,
            h => $"{h.Nickname} {h.BreedName} {h.SuitColor} {h.PassportChipCode}",
            "Поиск по кличке (Фаво...)...");

        var arenaCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "Конкурный манеж", "Крытый манеж 1", "Учебный манеж", "Открытый плац" },
            SelectedIndex = 0
        };
        arenaCombo.Classes.Add("compact");

        var durationCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "45 мин (1 акад. час)", "90 мин (2 акад. часа)", "135 мин (3 акад. часа)" },
            SelectedIndex = 0
        };
        durationCombo.Classes.Add("compact");

        var timeInput = new TextBox
        {
            Text = DateTime.Now.AddHours(1).ToString("HH:00"),
            PlaceholderText = "Например 15:00"
        };
        timeInput.Classes.Add("compact");

        var chkTrainer = new CheckBox
        {
            Content = "Услуги тренера по конкуру (+1 000 руб.)",
            IsChecked = true,
            Foreground = _textDarkBrown,
            FontSize = 13
        };

        var horseStatusNote = new TextBlock
        {
            FontSize = 12,
            Foreground = _textMediumBrown,
            TextWrapping = TextWrapping.Wrap
        };

        var costPreview = new TextBlock
        {
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            Foreground = _accentOrange
        };

        int SelectedMinutes() => durationCombo.SelectedIndex switch
        {
            1 => 90,
            2 => 135,
            _ => 45
        };

        void RefreshPreview()
        {
            var rider = riderCombo.SelectedItem as ClubRider;
            var horse = horseCombo.SelectedItem as HorseItem;
            int minutes = SelectedMinutes();
            bool hasTrainer = chkTrainer.IsChecked == true;
            decimal discount = rider?.DiscountRate ?? 0m;

            decimal total = ClubLogic.CalculateSessionCost(minutes, hasTrainer, discount);
            costPreview.Text = $"К оплате: {ClubLogic.FormatMoney(total)}";

            if (horse != null)
            {
                int usedMin = _data.GetHorseDailyMinutes(horse.Id, DateTime.Today);
                string vetTxt = horse.IsReadyForTraining ? "допущена" : "веткарантин (запись закрыта)";
                horseStatusNote.Text = $"Статус лошади: {vetTxt}, нагрузка сегодня: {usedMin / 60.0:0.0} / 3.0 ч";
                horseStatusNote.Foreground = !horse.IsReadyForTraining || usedMin + minutes > 180
                    ? Brush.Parse("#C62828")
                    : _textMediumBrown;
            }
            else
            {
                horseStatusNote.Text = "Лошадь не выбрана — измените строку поиска";
                horseStatusNote.Foreground = Brush.Parse("#C62828");
            }
        }

        riderCombo.SelectionChanged += (_, _) => RefreshPreview();
        horseCombo.SelectionChanged += (_, _) => RefreshPreview();
        durationCombo.SelectionChanged += (_, _) => RefreshPreview();
        chkTrainer.IsCheckedChanged += (_, _) => RefreshPreview();
        RefreshPreview();

        var formRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 12
        };
        var leftField = CreateFormField("Длительность", durationCombo);
        var rightField = CreateFormField("Время начала (сегодня)", timeInput);
        Grid.SetColumn(leftField, 0);
        Grid.SetColumn(rightField, 1);
        formRow.Children.Add(leftField);
        formRow.Children.Add(rightField);

        var summaryBox = new Border
        {
            Background = Brush.Parse("#FAF6F2"),
            BorderBrush = _borderSand,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10),
            Child = new StackPanel
            {
                Spacing = 4,
                Children = { horseStatusNote, costPreview }
            }
        };

        var btnSave = new Button { Content = "Создать запись" };
        btnSave.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSave.Click += (_, _) =>
        {
            if (riderCombo.SelectedItem is not ClubRider rider)
            {
                ShowPopupError(riderCombo, "Всадник не выбран — измените строку поиска");
                return;
            }
            if (horseCombo.SelectedItem is not HorseItem horse)
            {
                ShowPopupError(horseCombo, "Лошадь не выбрана — измените строку поиска");
                return;
            }

            if (!horse.IsReadyForTraining)
            {
                ShowPopupError(horseCombo, "Лошадь на веткарантине!");
                return;
            }

            int duration = SelectedMinutes();
            int currentMinutes = _data.GetHorseDailyMinutes(horse.Id, DateTime.Today);
            if (currentMinutes + duration > 180)
            {
                ShowPopupError(horseCombo, "Превышен лимит 3 часа/сутки!");
                return;
            }

            if (!ClubLogic.TryParseSessionTime(timeInput.Text, out var parsedTime))
            {
                ShowPopupError(timeInput, "Укажите время ЧЧ:ММ (07:00–22:00)");
                return;
            }

            DateTime sessionDt = DateTime.Today.Add(parsedTime);

            if (ClubLogic.HasHorseOrderOverlap(_data.Orders, horse.Id, horse.Nickname, sessionDt, duration))
            {
                ShowPopupError(timeInput, $"Лошадь «{horse.Nickname}» уже занята на {sessionDt:HH:mm}!");
                return;
            }

            bool hasTrainer = chkTrainer.IsChecked == true;
            decimal cost = ClubLogic.CalculateSessionCost(duration, hasTrainer, rider.DiscountRate);
            int seq = _data.NextOrderSequence++;
            int newId = _data.Orders.Count + 1;

            var newOrder = new RidingOrder
            {
                Id = newId,
                OrderNum = ClubLogic.FormatOrderNumber(DateTime.Now.Year, seq),
                UserId = _data.CurrentUser.Id,
                ClubRiderId = rider.Id,
                RiderName = rider.FullName,
                RiderDiscount = rider.DiscountRate,
                OrderDate = sessionDt,
                TotalPrice = cost,
                Status = ClubLogic.OrderStatuses.Booked,
                ArenaZone = arenaCombo.SelectedItem?.ToString() ?? "Конкурный манеж",
                Items =
                {
                    new RidingSessionItem
                    {
                        Id = newId,
                        OrderId = newId,
                        HorseId = horse.Id,
                        HorseName = horse.Nickname,
                        SessionDateTime = sessionDt,
                        DurationMinutes = duration,
                        HasTrainer = hasTrainer,
                        ItemCost = cost
                    }
                }
            };

            if (!Database.AddOrder(newOrder, out string dbErr))
            {
                ShowToast($"Ошибка сохранения в БД: {dbErr}");
                return;
            }

            _data.Orders.Insert(0, newOrder);
            int autoRejected = AutoRejectConflictingRequests(new ClientRequestItem
            {
                Id = -1,
                RequestType = "Тренировка и манеж",
                HorseId = horse.Id,
                TargetName = horse.Nickname,
                RequestedDateTime = sessionDt,
                DurationMinutes = duration
            });
            CloseModal();
            ShowToast(autoRejected > 0
                ? $"Создана запись {newOrder.OrderNum} | Автоотказ по заявкам: {autoRejected}"
                : $"Создана запись {newOrder.OrderNum}");
            ShowClubPage();
        };

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSave }
        };

        box.Children.Add(CreateFormField("Всадник", riderSelector));
        box.Children.Add(CreateFormField("Лошадь", horseSelector));
        box.Children.Add(CreateFormField("Манеж / Зона", arenaCombo));
        box.Children.Add(formRow);
        box.Children.Add(chkTrainer);
        box.Children.Add(summaryBox);
        box.Children.Add(buttons);

        ShowModal(box);
    }

    private void OpenCancelOrderModal(RidingOrder order)
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            $"Отмена заказа {order.OrderNum}",
            "Перевод статуса в «Отмена по ветпоказаниям»"));

        var reasonBox = new TextBox
        {
            PlaceholderText = "Укажите причину отмены (не менее 10 символов)..."
        };
        reasonBox.Classes.Add("compact");

        var btnConfirm = new Button { Content = "Подтвердить отмену" };
        btnConfirm.Classes.Add("compact");
        var btnClose = new Button { Content = "Назад" };
        btnClose.Classes.Add("secondary");
        btnClose.Click += (_, _) => CloseModal();

        btnConfirm.Click += (_, _) =>
        {
            string reason = (reasonBox.Text ?? string.Empty).Trim();
            if (reason.Length < 10)
            {
                ShowPopupError(reasonBox, "Укажите причину (не менее 10 символов)");
                return;
            }

            try
            {
                ClubLogic.TransitionOrderStatus(
                    order,
                    ClubLogic.OrderStatuses.CancelledVet,
                    horseReadyForTraining: true,
                    cancelReason: reason);
                foreach (var released in ClubLogic.ReleaseOrderEquipment(_data.Equipment, order.OrderNum))
                    Database.UpdateEquipmentStatus(released, out _);
                if (!Database.UpdateOrderStatus(order, out string dbErr))
                    ShowToast($"Ошибка БД: {dbErr}");
                else
                    ShowToast($"{order.OrderNum}: отмена по ветпоказаниям");
                CloseModal();
                ShowClubPage();
            }
            catch (InvalidOperationException ex)
            {
                ShowToast(ex.Message);
            }
        };

        box.Children.Add(CreateFormField("Причина", reasonBox));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnClose, btnConfirm }
        });

        ShowModal(box);
    }

    private void OpenRouteSheetModal(RidingOrder order)
    {
        var rentedForOrder = _data.Equipment.Where(e => e.OrderNum == order.OrderNum).ToList();
        string docText = ClubLogic.BuildRouteSheetText(order, rentedForOrder);
        string dateText = order.OrderDate.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture);
        string sourceConcat = ClubLogic.BuildIntegritySourceString(order.OrderNum, order.OrderDate, order.RiderName, order.TotalPrice, order.Items.Count);
        string sha = ClubLogic.ComputeDocumentSha256(order.OrderNum, order.OrderDate, order.RiderName, order.TotalPrice, order.Items.Count);

        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            "Маршрутный лист тренировки",
            "Акт проверки снаряжения и контроль целостности документа"));

        var docHeaderGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12
        };
        var docTitleStack = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock
                {
                    Text = order.OrderNum,
                    FontSize = 16,
                    FontWeight = FontWeight.Bold,
                    Foreground = Brushes.White
                },
                new TextBlock
                {
                    Text = $"КСК и ипподром «Аллюр» • от {dateText}",
                    FontSize = 11.5,
                    Foreground = _borderSand
                }
            }
        };
        var statusBadge = CreateOrderStatusBadge(order.Status);
        Grid.SetColumn(docTitleStack, 0);
        Grid.SetColumn(statusBadge, 1);
        docHeaderGrid.Children.Add(docTitleStack);
        docHeaderGrid.Children.Add(statusBadge);

        box.Children.Add(new Border
        {
            Background = _espressoDark,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 11),
            Child = docHeaderGrid
        });

        Border MakeInfoCell(string label, string value, string? subValue = null, bool highlightOrange = false)
        {
            var stack = new StackPanel { Spacing = 2 };
            stack.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 11,
                Foreground = _textMutedBrown
            });
            stack.Children.Add(new TextBlock
            {
                Text = value,
                FontSize = 13.5,
                FontWeight = FontWeight.Bold,
                Foreground = highlightOrange ? _accentOrange : _textDarkBrown,
                TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrWhiteSpace(subValue))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = subValue,
                    FontSize = 11,
                    Foreground = _textMediumBrown
                });
            }

            return new Border
            {
                Background = Brush.Parse("#FAF6F2"),
                BorderBrush = _borderSand,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 8),
                Child = stack
            };
        }

        var infoGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = 10,
            RowSpacing = 10
        };

        var cRider = MakeInfoCell("Всадник (контрагент)", order.RiderName,
            order.RiderDiscount > 0 ? $"Скидка по абонементу: {order.RiderDiscount:0}%" : "Базовый тариф (без скидки)");
        var cZone = MakeInfoCell("Манеж / Зона", order.ArenaZone, $"Позиций в заказе: {order.Items.Count}");
        var cTotal = MakeInfoCell("Итоговая стоимость", ClubLogic.FormatMoney(order.TotalPrice), "С учетом длительности и тренера", highlightOrange: true);
        var cDate = MakeInfoCell("Время занятия", dateText, "Длительность и нагрузка по нормативу");

        Grid.SetRow(cRider, 0); Grid.SetColumn(cRider, 0);
        Grid.SetRow(cZone, 0); Grid.SetColumn(cZone, 1);
        Grid.SetRow(cDate, 1); Grid.SetColumn(cDate, 0);
        Grid.SetRow(cTotal, 1); Grid.SetColumn(cTotal, 1);

        infoGrid.Children.Add(cRider);
        infoGrid.Children.Add(cZone);
        infoGrid.Children.Add(cDate);
        infoGrid.Children.Add(cTotal);
        box.Children.Add(infoGrid);

        if (!string.IsNullOrWhiteSpace(order.CancelReason))
        {
            box.Children.Add(new Border
            {
                Background = Brush.Parse("#FFEBEE"),
                BorderBrush = Brush.Parse("#EF9A9A"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 8),
                Child = new TextBlock
                {
                    Text = $"Причина отмены: {order.CancelReason}",
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = Brush.Parse("#C62828"),
                    TextWrapping = TextWrapping.Wrap
                }
            });
        }

        var sessionsStack = new StackPanel { Spacing = 6 };
        sessionsStack.Children.Add(new TextBlock
        {
            Text = "Позиции тренировки",
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            Foreground = _textDarkBrown
        });

        foreach (var item in order.Items)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 10
            };
            var left = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock
                    {
                        Text = $"Лошадь: {item.HorseName}",
                        FontSize = 13,
                        FontWeight = FontWeight.Bold,
                        Foreground = _textDarkBrown
                    },
                    new TextBlock
                    {
                        Text = $"{item.SessionDateTime:dd.MM.yyyy HH:mm} • {item.DurationMinutes} мин • {(item.HasTrainer ? "С тренером (+1 000 руб.)" : "Без тренера")}",
                        FontSize = 11.5,
                        Foreground = _textMediumBrown
                    }
                }
            };
            var right = new TextBlock
            {
                Text = ClubLogic.FormatMoney(item.ItemCost),
                FontSize = 13,
                FontWeight = FontWeight.Bold,
                Foreground = _textDarkBrown,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(left, 0);
            Grid.SetColumn(right, 1);
            row.Children.Add(left);
            row.Children.Add(right);

            sessionsStack.Children.Add(new Border
            {
                Background = Brushes.White,
                BorderBrush = _borderSand,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 8),
                Child = row
            });
        }

        if (rentedForOrder.Count > 0)
        {
            var eqText = string.Join(", ", rentedForOrder.Select(e => $"{e.InventoryCode} ({e.Name}, {e.Size})"));
            sessionsStack.Children.Add(new Border
            {
                Background = Brush.Parse("#FFF8F1"),
                BorderBrush = Brush.Parse("#FFCC80"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(11, 8),
                Child = new TextBlock
                {
                    Text = $"Выданное снаряжение: {eqText}",
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    TextWrapping = TextWrapping.Wrap
                }
            });
        }

        box.Children.Add(sessionsStack);

        Border MakeCheckRow(string text)
        {
            var r = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                Children =
                {
                    CreateBadge("OK", "#E8F5E9", "#2E7D32", "#A5D6A7"),
                    new TextBlock
                    {
                        Text = text,
                        FontSize = 12,
                        Foreground = _textDarkBrown,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextWrapping = TextWrapping.Wrap
                    }
                }
            };
            return new Border { Child = r };
        }

        var actStack = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new TextBlock
                {
                    Text = "Акт проверки снаряжения",
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = _textDarkBrown
                },
                MakeCheckRow("Седло и подпруга проверены, приструги зафиксированы"),
                MakeCheckRow("Уздечка и повод исправны, трензель подобран по размеру"),
                MakeCheckRow("Защитный шлем надет и отрегулирован перед выходом в манеж"),
                new Border
                {
                    BorderBrush = _borderSand,
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    Padding = new Thickness(0, 8, 0, 0),
                    Margin = new Thickness(0, 4, 0, 0),
                    Child = new TextBlock
                    {
                        Text = "Инструктор по верховой езде: _______________________  (подпись)",
                        FontSize = 12,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = _textMediumBrown
                    }
                }
            }
        };

        box.Children.Add(new Border
        {
            Background = Brush.Parse("#FAF6F2"),
            BorderBrush = _borderSand,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 10),
            Child = actStack
        });

        box.Children.Add(new Border
        {
            Background = Brush.Parse("#F5EFE8"),
            BorderBrush = _borderSand,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(11, 8),
            Child = new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new TextBlock
                    {
                        Text = "Контроль целостности документа (SHA-256)",
                        FontSize = 11,
                        FontWeight = FontWeight.Bold,
                        Foreground = _textMediumBrown
                    },
                    new TextBlock
                    {
                        Text = $"Данные: {sourceConcat}",
                        FontSize = 11,
                        Foreground = _textDarkBrown,
                        TextWrapping = TextWrapping.Wrap
                    },
                    new TextBlock
                    {
                        Text = sha,
                        FontFamily = new FontFamily("Consolas, Courier New, monospace"),
                        FontSize = 10.5,
                        Foreground = _textMutedBrown,
                        TextWrapping = TextWrapping.Wrap
                    }
                }
            }
        });

        var savedLabel = new TextBlock
        {
            FontSize = 12,
            Foreground = Brush.Parse("#2E7D32"),
            IsVisible = false,
            TextWrapping = TextWrapping.Wrap
        };

        var btnExport = new Button { Content = "Сохранить в файл (.txt)..." };
        btnExport.Classes.Add("compact");
        var btnClose = new Button { Content = "Закрыть" };
        btnClose.Classes.Add("secondary");
        btnClose.Click += (_, _) => CloseModal();

        btnExport.Click += async (_, _) =>
        {
            try
            {
                var sp = TopLevel.GetTopLevel(this)?.StorageProvider;
                if (sp != null && sp.CanSave)
                {
                    IStorageFolder? startFolder = null;
                    try
                    {
                        startFolder = await sp.TryGetWellKnownFolderAsync(WellKnownFolder.Documents);
                    }
                    catch
                    {
                    }

                    var file = await sp.SaveFilePickerAsync(new FilePickerSaveOptions
                    {
                        Title = "Сохранить маршрутный лист тренировки (SHA-256)",
                        SuggestedFileName = $"{order.OrderNum}.txt",
                        DefaultExtension = "txt",
                        SuggestedStartLocation = startFolder,
                        FileTypeChoices = new[] { FilePickerFileTypes.TextPlain, FilePickerFileTypes.All },
                        ShowOverwritePrompt = true
                    });

                    if (file == null)
                        return;

                    await using (var stream = await file.OpenWriteAsync())
                    {
                        if (stream.CanSeek)
                            stream.SetLength(0);
                        await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                        await writer.WriteAsync(docText);
                    }

                    string savedPath = file.TryGetLocalPath() ?? file.Path.LocalPath;
                    savedLabel.Text = $"Документ сохранён: {savedPath}";
                    savedLabel.IsVisible = true;
                    ShowToast($"Маршрутный лист сохранён: {Path.GetFileName(savedPath)}");
                    return;
                }

                string docsDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string exportDir = !string.IsNullOrWhiteSpace(docsDir)
                    ? Path.Combine(docsDir, "AllyurExports")
                    : Path.Combine(AppContext.BaseDirectory, "Exports");
                Directory.CreateDirectory(exportDir);
                string filePath = Path.Combine(exportDir, $"{order.OrderNum}.txt");
                await File.WriteAllTextAsync(filePath, docText, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
                savedLabel.Text = $"Документ сохранён: {filePath}";
                savedLabel.IsVisible = true;
                ShowToast($"Экспортирован файл {order.OrderNum}.txt");
            }
            catch (Exception ex)
            {
                ShowToast($"Ошибка сохранения файла: {ex.Message}");
            }
        };

        box.Children.Add(savedLabel);
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnClose, btnExport }
        });

        ShowModal(box);
    }

    // вкладка снаряжения

    private Control BuildClubEquipmentTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var toolbar = new Grid
        {
            ColumnDefinitions = IsArenaAdmin
                ? new ColumnDefinitions("*,Auto,Auto")
                : new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 10
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск по инв. номеру, названию (седло, шлем) или всаднику...",
            Text = _clubSearchQuery
        };
        searchBox.Classes.Add("compact");

        var filterCombo = new ComboBox
        {
            Width = 175,
            ItemsSource = new[] { "Все", "Свободно", "В аренде", "На проверке" },
            SelectedItem = _equipStatusFilter
        };
        filterCombo.Classes.Add("compact");

        Grid.SetColumn(searchBox, 0);
        Grid.SetColumn(filterCombo, 1);
        toolbar.Children.Add(searchBox);
        toolbar.Children.Add(filterCombo);

        if (IsArenaAdmin)
        {
            var btnAddEquip = new Button { Content = "+ Добавить снаряжение" };
            btnAddEquip.Classes.Add("compact");
            btnAddEquip.Click += (_, _) => OpenAddEquipmentModal();
            Grid.SetColumn(btnAddEquip, 2);
            toolbar.Children.Add(btnAddEquip);
        }

        Grid.SetRow(toolbar, 0);
        grid.Children.Add(toolbar);

        const string cols = "85,1.5*,100,95,1.3*,100,115,195";
        var header = CreateTableHeader(cols, new[]
        {
            ("Инв. N", 0),
            ("Наименование", 1),
            ("Категория", 2),
            ("Размер", 3),
            ("Арендатор / Заказ", 4),
            ("Тариф", 5),
            ("Статус", 6),
            ("Действие", 7)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();
            string q = _clubSearchQuery.Trim();

            var filtered = _data.Equipment.Where(e =>
            {
                if (_equipStatusFilter != "Все" && e.Status != _equipStatusFilter)
                    return false;
                if (string.IsNullOrEmpty(q))
                    return true;
                return e.InventoryCode.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || e.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || e.Category.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || e.RentedByRider.Contains(q, StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(e => e.Status == "Свободно" ? 0 : e.Status == "На проверке" ? 1 : 2)
            .ThenBy(e => e.InventoryCode)
            .ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = "Снаряжение по выбранному запросу не найдено.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var item = filtered[idx];
                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var colCode = new TextBlock
                {
                    Text = item.InventoryCode,
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = _textMediumBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var colName = new TextBlock
                {
                    Text = item.Name,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var colCat = new TextBlock
                {
                    Text = item.Category,
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var colSize = new TextBlock
                {
                    Text = item.Size,
                    FontSize = 12,
                    Foreground = _textMediumBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var colRider = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = item.RentedByRider,
                            FontSize = 12,
                            FontWeight = item.Status == "В аренде" ? FontWeight.SemiBold : FontWeight.Normal,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = item.OrderNum == "-" ? "Склад амуниции" : item.OrderNum,
                            FontSize = 11,
                            Foreground = _textMutedBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };

                var colRate = new TextBlock
                {
                    Text = $"{item.PricePerHour:0} руб./ч",
                    FontSize = 12,
                    FontWeight = FontWeight.Bold,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var statusBadge = item.Status switch
                {
                    "Свободно" => CreateBadge("Свободно", "#E8F5E9", "#2E7D32", "#A5D6A7"),
                    "В аренде" => CreateBadge("В аренде", "#FFF3E0", "#E65100", "#FFCC80"),
                    _ => CreateBadge("На проверке", "#EFEBE9", "#5D4037", "#BCAAA4")
                };

                var actionPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (IsClient)
                {
                    if (item.Status == "Свободно")
                    {
                        var btnRequest = new Button { Content = "Запросить аренду" };
                        btnRequest.Classes.Add("table-btn");
                        btnRequest.Click += (_, _) => OpenEquipmentRequestModal(item);
                        actionPanel.Children.Add(btnRequest);
                    }
                    else
                    {
                        actionPanel.Children.Add(new TextBlock
                        {
                            Text = "Недоступно",
                            FontSize = 11,
                            Foreground = _textMutedBrown
                        });
                    }
                }
                else if (IsArenaAdmin)
                {
                    if (item.Status == "Свободно")
                    {
                        var btnRent = new Button { Content = "Выдать в аренду" };
                        btnRent.Classes.Add("table-btn");
                        btnRent.Click += (_, _) => OpenRentEquipmentModal(item);
                        actionPanel.Children.Add(btnRent);
                    }
                    else if (item.Status == "В аренде")
                    {
                        var btnReturn = new Button { Content = "Возврат" };
                        btnReturn.Classes.Add("table-secondary");
                        ToolTip.SetTip(btnReturn, "Принять возврат на склад");
                        btnReturn.Click += (_, _) =>
                        {
                            item.Status = "Свободно";
                            item.RentedByRider = "-";
                            item.OrderNum = "-";
                            Database.UpdateEquipmentStatus(item, out _);
                            ShowToast($"{item.InventoryCode}: снаряжение возвращено на склад");
                            ShowClubPage();
                        };

                        var btnPenalty = new Button { Content = "Штраф" };
                        btnPenalty.Classes.Add("table-danger");
                        ToolTip.SetTip(btnPenalty, "Выписать штраф за порчу или просрочку возврата снаряжения");
                        btnPenalty.Click += (_, _) => OpenIssuePenaltyModal(
                            "Администратор манежа",
                            item.RentedByRider,
                            $"{item.InventoryCode} {item.Name}",
                            "Порча снаряжения");

                        actionPanel.Children.Add(btnReturn);
                        actionPanel.Children.Add(btnPenalty);
                    }
                    else
                    {
                        var btnApprove = new Button { Content = "Допустить" };
                        btnApprove.Classes.Add("table-success");
                        btnApprove.Click += (_, _) =>
                        {
                            item.Status = "Свободно";
                            Database.UpdateEquipmentStatus(item, out _);
                            ShowToast($"{item.InventoryCode}: проверка пройдена");
                            ShowClubPage();
                        };
                        actionPanel.Children.Add(btnApprove);
                    }
                }
                else
                {
                    actionPanel.Children.Add(new TextBlock
                    {
                        Text = "Просмотр",
                        FontSize = 11,
                        Foreground = _textMutedBrown
                    });
                }

                Grid.SetColumn(colCode, 0);
                Grid.SetColumn(colName, 1);
                Grid.SetColumn(colCat, 2);
                Grid.SetColumn(colSize, 3);
                Grid.SetColumn(colRider, 4);
                Grid.SetColumn(colRate, 5);
                Grid.SetColumn(statusBadge, 6);
                Grid.SetColumn(actionPanel, 7);

                rowGrid.Children.Add(colCode);
                rowGrid.Children.Add(colName);
                rowGrid.Children.Add(colCat);
                rowGrid.Children.Add(colSize);
                rowGrid.Children.Add(colRider);
                rowGrid.Children.Add(colRate);
                rowGrid.Children.Add(statusBadge);
                rowGrid.Children.Add(actionPanel);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clubSearchQuery = searchBox.Text ?? string.Empty;
            PopulateRows();
        };

        filterCombo.SelectionChanged += (_, _) =>
        {
            _equipStatusFilter = filterCombo.SelectedItem?.ToString() ?? "Все";
            PopulateRows();
        };

        PopulateRows();
        return grid;
    }

    private void OpenRentEquipmentModal(EquipmentRentalItem item)
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            $"Выдача: {item.Name}",
            $"Инв. N {item.InventoryCode}, размер {item.Size}, {item.PricePerHour:0} руб./час"));

        var (riderSelector, riderCombo) = CreateSearchableComboBox(
            _data.Riders,
            r => $"{r.FullName} {r.Phone}",
            "Поиск по ФИО...");

        var orderChoices = _data.Orders
            .Where(o => !ClubLogic.IsClosedStatus(o.Status))
            .Select(o => new OrderChoiceOption { OrderNum = o.OrderNum, Label = $"{o.OrderNum} • {o.RiderName}" })
            .Prepend(new OrderChoiceOption { OrderNum = string.Empty, Label = "Без привязки к заказу" })
            .ToList();

        var (orderSelector, orderCombo) = CreateSearchableComboBox(
            orderChoices,
            o => o.Label,
            "Поиск заказа (номер, ФИО)...",
            orderChoices[0]);

        var btnConfirm = new Button { Content = "Выдать всаднику" };
        btnConfirm.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnConfirm.Click += (_, _) =>
        {
            if (riderCombo.SelectedItem is not ClubRider rider)
            {
                ShowPopupError(riderCombo, "Всадник не выбран — измените строку поиска");
                return;
            }
            if (orderCombo.SelectedItem is not OrderChoiceOption orderChoice)
            {
                ShowPopupError(orderCombo, "Заказ не выбран — измените строку поиска");
                return;
            }

            item.Status = "В аренде";
            item.RentedByRider = rider.FullName;
            item.OrderNum = string.IsNullOrEmpty(orderChoice.OrderNum) ? "Разовая аренда" : orderChoice.OrderNum;
            Database.UpdateEquipmentStatus(item, out _);

            int autoRejected = AutoRejectConflictingRequests(new ClientRequestItem
            {
                Id = -1,
                RequestType = "Аренда снаряжения",
                EquipmentCode = item.InventoryCode,
                TargetName = item.InventoryCode
            });

            CloseModal();
            ShowToast(autoRejected > 0
                ? $"{item.InventoryCode} выдан: {rider.FullName} | Автоотказ по заявкам: {autoRejected}"
                : $"{item.InventoryCode} выдан: {rider.FullName}");
            ShowClubPage();
        };

        box.Children.Add(CreateFormField("Всадник", riderSelector));
        box.Children.Add(CreateFormField("Заказ на тренировку", orderSelector));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnConfirm }
        });

        ShowModal(box);
    }

    private void OpenAddEquipmentModal()
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader("Новое снаряжение", "Добавление единицы экипировки в прокат"));

        var txtName = new TextBox { PlaceholderText = "Например: Шлем конкурный Samshield" };
        txtName.Classes.Add("compact");

        var catCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[] { "Седло", "Шлем", "Защита", "Амуниция" },
            SelectedIndex = 0
        };
        catCombo.Classes.Add("compact");

        var txtSize = new TextBox { PlaceholderText = "Например: 17.5\" или M (55-58)" };
        txtSize.Classes.Add("compact");

        var txtRate = new TextBox { Text = "350", PlaceholderText = "Цена в руб/час" };
        txtRate.Classes.Add("compact");

        var btnSave = new Button { Content = "Добавить" };
        btnSave.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSave.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                ShowPopupError(txtName, "Введите название");
                return;
            }
            decimal.TryParse(txtRate.Text, out decimal rate);
            if (rate <= 0) rate = 300m;

            int id = _data.NextEquipmentId++;
            var newEquip = new EquipmentRentalItem
            {
                Id = id,
                InventoryCode = $"EQ-{id:D3}",
                Name = txtName.Text.Trim(),
                Category = catCombo.SelectedItem?.ToString() ?? "Седло",
                Size = string.IsNullOrWhiteSpace(txtSize.Text) ? "Универсал" : txtSize.Text.Trim(),
                PricePerHour = rate,
                Status = "Свободно",
                RentedByRider = "-",
                OrderNum = "-"
            };

            if (!Database.AddEquipment(newEquip, out string dbErr))
            {
                ShowToast($"Ошибка БД: {dbErr}");
                return;
            }

            _data.Equipment.Add(newEquip);

            CloseModal();
            ShowToast($"Добавлено снаряжение {newEquip.InventoryCode}");
            ShowClubPage();
        };

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*"),
            ColumnSpacing = 12
        };
        var fSize = CreateFormField("Размер", txtSize);
        var fRate = CreateFormField("Тариф (руб./час)", txtRate);
        Grid.SetColumn(fSize, 0);
        Grid.SetColumn(fRate, 1);
        row.Children.Add(fSize);
        row.Children.Add(fRate);

        box.Children.Add(CreateFormField("Наименование", txtName));
        box.Children.Add(CreateFormField("Категория", catCombo));
        box.Children.Add(row);
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSave }
        });

        ShowModal(box);
    }

    // вкладка всадников и скидок

    private Control BuildClubRidersTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 10
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск всадника по ФИО, телефону или уровню...",
            Text = _clubSearchQuery
        };
        searchBox.Classes.Add("compact");

        var btnNewRider = new Button { Content = "+ Добавить всадника" };
        btnNewRider.Classes.Add("compact");

        Grid.SetColumn(searchBox, 0);
        Grid.SetColumn(btnNewRider, 1);
        toolbar.Children.Add(searchBox);
        toolbar.Children.Add(btnNewRider);

        Grid.SetRow(toolbar, 0);
        grid.Children.Add(toolbar);

        const string cols = "1.45*,135,145,1.25*,85,105,115";
        var header = CreateTableHeader(cols, new[]
        {
            ("ФИО всадника", 0),
            ("Телефон", 1),
            ("Уровень подготовки", 2),
            ("Тарифный статус", 3),
            ("Скидка", 4),
            ("Тренировки", 5),
            ("Действие", 6)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();
            string q = _clubSearchQuery.Trim();

            var filtered = _data.Riders.Where(r =>
                string.IsNullOrEmpty(q)
                || r.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)
                || r.Phone.Contains(q, StringComparison.OrdinalIgnoreCase)
                || r.SkillLevel.Contains(q, StringComparison.OrdinalIgnoreCase)
                || ClubLogic.GetMembershipLabel(r.DiscountRate).Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = "Всадники по выбранному запросу не найдены.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var rider = filtered[idx];
                int sessionCount = _data.GetRiderSessionCount(rider.Id, rider.FullName);
                string tariffLabel = ClubLogic.GetMembershipLabel(rider.DiscountRate);

                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var cName = new TextBlock
                {
                    Text = rider.FullName,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cPhone = new TextBlock
                {
                    Text = rider.Phone,
                    FontSize = 12,
                    Foreground = _textMediumBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cSkill = new TextBlock
                {
                    Text = rider.SkillLevel,
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cMember = new TextBlock
                {
                    Text = tariffLabel,
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cDisc = rider.DiscountRate > 0
                    ? CreateBadge($"-{rider.DiscountRate:0}%", "#FFF3E0", "#E65100", "#FFCC80")
                    : CreateBadge("0%", "#F5F5F5", "#757575");

                var cSessions = new TextBlock
                {
                    Text = $"{sessionCount} зан.",
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textMediumBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var btnEdit = new Button { Content = "Уровень" };
                btnEdit.Classes.Add("table-btn");
                ToolTip.SetTip(btnEdit, "Изменить уровень подготовки и скидку клиента");
                btnEdit.Click += (_, _) => OpenEditRiderDiscountModal(rider);

                var cAction = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { btnEdit }
                };

                Grid.SetColumn(cName, 0);
                Grid.SetColumn(cPhone, 1);
                Grid.SetColumn(cSkill, 2);
                Grid.SetColumn(cMember, 3);
                Grid.SetColumn(cDisc, 4);
                Grid.SetColumn(cSessions, 5);
                Grid.SetColumn(cAction, 6);

                rowGrid.Children.Add(cName);
                rowGrid.Children.Add(cPhone);
                rowGrid.Children.Add(cSkill);
                rowGrid.Children.Add(cMember);
                rowGrid.Children.Add(cDisc);
                rowGrid.Children.Add(cSessions);
                rowGrid.Children.Add(cAction);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clubSearchQuery = searchBox.Text ?? string.Empty;
            PopulateRows();
        };

        btnNewRider.Click += (_, _) => OpenAddRiderModal();

        PopulateRows();
        return grid;
    }

    private void OpenAddRiderModal()
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader("Новый всадник", "Добавление клиента в базу и назначение скидки по уровню"));

        var txtName = new TextBox { PlaceholderText = "ФИО полностью" };
        txtName.Classes.Add("compact");

        var txtPhone = new TextBox { PlaceholderText = "+7 (900) 000-00-00" };
        txtPhone.Classes.Add("compact");

        var skillOptions = new[]
        {
            ("Начинающий", "Начинающий (скидка 0%)"),
            ("Любитель", "Любитель (скидка 5%)"),
            ("Опытный всадник", "Опытный всадник (скидка 10%)"),
            ("Спортсмен (конкур)", "Спортсмен (конкур) (скидка 15%)"),
            ("Льготный / Безлимит", "Льготный / Безлимит (скидка 20%)")
        };

        var skillCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = skillOptions.Select(s => s.Item2).ToArray(),
            SelectedIndex = 1
        };
        skillCombo.Classes.Add("compact");

        var btnSave = new Button { Content = "Сохранить всадника" };
        btnSave.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSave.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(txtName.Text))
            {
                ShowPopupError(txtName, "Введите ФИО");
                return;
            }

            string skill = skillOptions[Math.Clamp(skillCombo.SelectedIndex, 0, skillOptions.Length - 1)].Item1;
            decimal disc = ClubLogic.GetDiscountForSkill(skill);

            var newRider = new ClubRider
            {
                Id = _data.NextRiderId++,
                FullName = txtName.Text.Trim(),
                Phone = string.IsNullOrWhiteSpace(txtPhone.Text) ? "+7 (900) 000-00-00" : txtPhone.Text.Trim(),
                SkillLevel = skill,
                DiscountRate = disc,
                MembershipName = ClubLogic.GetMembershipLabel(disc),
                RemainingSessions = "0 зан."
            };

            if (!Database.AddRider(newRider, out string dbErr))
            {
                ShowToast($"Ошибка сохранения в БД: {dbErr}");
                return;
            }

            _data.Riders.Add(newRider);
            CloseModal();
            ShowToast($"Добавлен всадник {newRider.FullName} ({skill}, скидка {disc:0}%)");
            ShowClubPage();
        };

        box.Children.Add(CreateFormField("ФИО всадника", txtName));
        box.Children.Add(CreateFormField("Телефон", txtPhone));
        box.Children.Add(CreateFormField("Уровень подготовки и скидка", skillCombo));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSave }
        });

        ShowModal(box);
    }

    private void OpenEditRiderDiscountModal(ClubRider rider)
    {
        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            $"Уровень и скидка: {rider.FullName}",
            $"Текущий статус: {rider.SkillLevel} (скидка {rider.DiscountRate:0}%)"));

        var skillOptions = new[]
        {
            ("Начинающий", "Начинающий (скидка 0%)"),
            ("Любитель", "Любитель (скидка 5%)"),
            ("Опытный всадник", "Опытный всадник (скидка 10%)"),
            ("Спортсмен (конкур)", "Спортсмен (конкур) (скидка 15%)"),
            ("Льготный / Безлимит", "Льготный / Безлимит (скидка 20%)")
        };

        int curIdx = Array.FindIndex(skillOptions, o => o.Item1.Equals(rider.SkillLevel, StringComparison.OrdinalIgnoreCase));
        if (curIdx < 0) curIdx = 1;

        var skillCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = skillOptions.Select(s => s.Item2).ToArray(),
            SelectedIndex = curIdx
        };
        skillCombo.Classes.Add("compact");

        var txtPhone = new TextBox
        {
            Text = rider.Phone,
            PlaceholderText = "+7 (900) 000-00-00"
        };
        txtPhone.Classes.Add("compact");

        var btnSave = new Button { Content = "Сохранить" };
        btnSave.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSave.Click += (_, _) =>
        {
            string skill = skillOptions[Math.Clamp(skillCombo.SelectedIndex, 0, skillOptions.Length - 1)].Item1;
            decimal disc = ClubLogic.GetDiscountForSkill(skill);
            string phone = string.IsNullOrWhiteSpace(txtPhone.Text) ? rider.Phone : txtPhone.Text.Trim();

            if (!Database.UpdateRiderDiscount(rider.Id, skill, disc, phone, out string err))
            {
                ShowToast($"Ошибка БД: {err}");
                return;
            }

            rider.SkillLevel = skill;
            rider.DiscountRate = disc;
            rider.MembershipName = ClubLogic.GetMembershipLabel(disc);
            rider.Phone = phone;

            CloseModal();
            ShowToast($"{rider.FullName}: обновлен уровень «{skill}» (-{disc:0}%)");
            ShowClubPage();
        };

        box.Children.Add(CreateFormField("Уровень / тариф", skillCombo));
        box.Children.Add(CreateFormField("Телефон", txtPhone));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSave }
        });

        ShowModal(box);
    }

    // вкладка штрафов для админа

    private Control BuildAdminPenaltiesTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 10
        };

        var searchBox = new TextBox
        {
            PlaceholderText = "Поиск штрафа по клиенту, причине, объекту или автору...",
            Text = _clubSearchQuery
        };
        searchBox.Classes.Add("compact");

        var filterCombo = new ComboBox
        {
            Width = 175,
            ItemsSource = new[] { "Все", "Не оплачен", "Оплачен", "Списан" },
            SelectedItem = _penaltyStatusFilter
        };
        filterCombo.Classes.Add("compact");

        var btnIssue = new Button { Content = "+ Выписать штраф" };
        btnIssue.Classes.Add("compact");
        btnIssue.Click += (_, _) => OpenIssuePenaltyModal("Администратор манежа");

        Grid.SetColumn(searchBox, 0);
        Grid.SetColumn(filterCombo, 1);
        Grid.SetColumn(btnIssue, 2);
        toolbar.Children.Add(searchBox);
        toolbar.Children.Add(filterCombo);
        toolbar.Children.Add(btnIssue);

        Grid.SetRow(toolbar, 0);
        grid.Children.Add(toolbar);

        const string cols = "105,1.25*,1.15*,1.45*,1.05*,90,115,180";
        var header = CreateTableHeader(cols, new[]
        {
            ("Дата", 0),
            ("Всадник / Клиент", 1),
            ("Категория и объект", 2),
            ("Причина нарушения", 3),
            ("Выписал", 4),
            ("Сумма", 5),
            ("Статус", 6),
            ("Действия", 7)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();
            string q = _clubSearchQuery.Trim();

            var filtered = _data.Penalties.Where(p =>
            {
                if (_penaltyStatusFilter != "Все" && p.Status != _penaltyStatusFilter)
                    return false;
                if (string.IsNullOrEmpty(q))
                    return true;
                return p.RiderName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || p.Category.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || p.Reason.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || p.TargetObject.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || p.IssuedByName.Contains(q, StringComparison.OrdinalIgnoreCase);
            })
            .OrderBy(p => p.Status == "Не оплачен" ? 0 : 1)
            .ThenByDescending(p => p.CreatedAt)
            .ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = "Штрафов по выбранному фильтру не найдено.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var p = filtered[idx];
                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var cDate = new TextBlock
                {
                    Text = p.CreatedAt.ToString("dd.MM.yyyy"),
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cRider = new TextBlock
                {
                    Text = p.RiderName,
                    FontSize = 13,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cCat = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = p.Category,
                            FontSize = 12,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = _textMediumBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = p.TargetObject,
                            FontSize = 11,
                            Foreground = _textMutedBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };
                var cReason = new TextBlock
                {
                    Text = p.Reason,
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cIssuer = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = p.IssuedByName,
                            FontSize = 11.5,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = p.IssuerRole == "Главный берейтор-зоотехник" ? "Зоотехник" : "Админ манежа",
                            FontSize = 10.5,
                            Foreground = _textMutedBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };
                var cAmount = new TextBlock
                {
                    Text = ClubLogic.FormatMoney(p.Amount),
                    FontSize = 12.5,
                    FontWeight = FontWeight.Bold,
                    Foreground = p.Status == "Не оплачен" ? Brush.Parse("#9F1239") : _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cStatus = CreatePenaltyStatusBadge(p.Status);

                var actionPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 5,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (p.Status == "Не оплачен")
                {
                    var btnPay = new Button { Content = "Оплачен" };
                    btnPay.Classes.Add("table-success");
                    btnPay.Click += (_, _) =>
                    {
                        if (!Database.UpdatePenaltyStatus(p.Id, "Оплачен", out string err))
                        {
                            ShowToast($"Ошибка БД: {err}");
                            return;
                        }
                        p.Status = "Оплачен";
                        ShowToast($"Штраф #{p.Id} отмечен как оплаченный");
                        ShowClubPage();
                    };

                    var btnWaive = new Button { Content = "Списать" };
                    btnWaive.Classes.Add("table-secondary");
                    btnWaive.Click += (_, _) =>
                    {
                        if (!Database.UpdatePenaltyStatus(p.Id, "Списан", out string err))
                        {
                            ShowToast($"Ошибка БД: {err}");
                            return;
                        }
                        p.Status = "Списан";
                        ShowToast($"Штраф #{p.Id} списан");
                        ShowClubPage();
                    };

                    actionPanel.Children.Add(btnPay);
                    actionPanel.Children.Add(btnWaive);
                }
                else
                {
                    actionPanel.Children.Add(new TextBlock
                    {
                        Text = "Закрыт",
                        FontSize = 11,
                        Foreground = _textMutedBrown
                    });
                }

                Grid.SetColumn(cDate, 0);
                Grid.SetColumn(cRider, 1);
                Grid.SetColumn(cCat, 2);
                Grid.SetColumn(cReason, 3);
                Grid.SetColumn(cIssuer, 4);
                Grid.SetColumn(cAmount, 5);
                Grid.SetColumn(cStatus, 6);
                Grid.SetColumn(actionPanel, 7);

                rowGrid.Children.Add(cDate);
                rowGrid.Children.Add(cRider);
                rowGrid.Children.Add(cCat);
                rowGrid.Children.Add(cReason);
                rowGrid.Children.Add(cIssuer);
                rowGrid.Children.Add(cAmount);
                rowGrid.Children.Add(cStatus);
                rowGrid.Children.Add(actionPanel);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        searchBox.TextChanged += (_, _) =>
        {
            _clubSearchQuery = searchBox.Text ?? string.Empty;
            PopulateRows();
        };

        filterCombo.SelectionChanged += (_, _) =>
        {
            _penaltyStatusFilter = filterCombo.SelectedItem?.ToString() ?? "Все";
            PopulateRows();
        };

        PopulateRows();
        return grid;
    }

    // вкладка штрафов для клиента

    private Control BuildClientPenaltiesTab()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*"),
            RowSpacing = 10
        };

        var myPenalties = _data.Penalties
            .Where(p => p.RiderName.Equals(_data.CurrentUser.FullName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        decimal unpaidSum = myPenalties.Where(p => p.Status == "Не оплачен").Sum(p => p.Amount);

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 10
        };

        var summaryBanner = new Border
        {
            Background = unpaidSum > 0 ? Brush.Parse("#FFF1F2") : Brush.Parse("#E8F5E9"),
            BorderBrush = unpaidSum > 0 ? Brush.Parse("#FECDD3") : Brush.Parse("#A5D6A7"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8),
            Child = new TextBlock
            {
                Text = unpaidSum > 0
                    ? $"Итого неоплаченных штрафов: {ClubLogic.FormatMoney(unpaidSum)} (оплата оформляется у администратора манежа)"
                    : "Неоплаченных штрафов нет — нарушений не зафиксировано",
                FontSize = 12.5,
                FontWeight = FontWeight.SemiBold,
                Foreground = unpaidSum > 0 ? Brush.Parse("#9F1239") : Brush.Parse("#2E7D32"),
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        var filterCombo = new ComboBox
        {
            Width = 175,
            ItemsSource = new[] { "Все", "Не оплачен", "Оплачен", "Списан" },
            SelectedItem = _penaltyStatusFilter
        };
        filterCombo.Classes.Add("compact");

        Grid.SetColumn(summaryBanner, 0);
        Grid.SetColumn(filterCombo, 2);
        toolbar.Children.Add(summaryBanner);
        toolbar.Children.Add(filterCombo);

        Grid.SetRow(toolbar, 0);
        grid.Children.Add(toolbar);

        const string cols = "105,1.25*,1.15*,1.65*,1.1*,100,120";
        var header = CreateTableHeader(cols, new[]
        {
            ("Дата", 0),
            ("Категория", 1),
            ("Объект", 2),
            ("Причина", 3),
            ("Кто выписал", 4),
            ("Сумма", 5),
            ("Статус", 6)
        }, darkStyle: false);

        Grid.SetRow(header, 1);
        grid.Children.Add(header);

        var rowsHost = new StackPanel { Spacing = 0 };
        var scroller = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = rowsHost
        };
        Grid.SetRow(scroller, 2);
        grid.Children.Add(scroller);

        void PopulateRows()
        {
            rowsHost.Children.Clear();

            var filtered = myPenalties
                .Where(p => _penaltyStatusFilter == "Все" || p.Status == _penaltyStatusFilter)
                .OrderBy(p => p.Status == "Не оплачен" ? 0 : 1)
                .ThenByDescending(p => p.CreatedAt)
                .ToList();

            if (filtered.Count == 0)
            {
                rowsHost.Children.Add(new TextBlock
                {
                    Text = "У вас нет зафиксированных штрафов.",
                    Foreground = _textMutedBrown,
                    FontSize = 13,
                    Margin = new Thickness(14, 20)
                });
                return;
            }

            for (int idx = 0; idx < filtered.Count; idx++)
            {
                var p = filtered[idx];
                var rowGrid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions(cols),
                    ColumnSpacing = 8,
                    Margin = new Thickness(14, 10)
                };

                var cDate = new TextBlock
                {
                    Text = p.CreatedAt.ToString("dd.MM.yyyy"),
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cCat = new TextBlock
                {
                    Text = p.Category,
                    FontSize = 12,
                    FontWeight = FontWeight.SemiBold,
                    Foreground = _textMediumBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cTarget = new TextBlock
                {
                    Text = p.TargetObject,
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cReason = new TextBlock
                {
                    Text = p.Reason,
                    FontSize = 12,
                    Foreground = _textDarkBrown,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center
                };
                string issuerRoleShort = p.IssuerRole == "Главный берейтор-зоотехник" ? "Зоотехник" : "Администратор";
                var cIssuer = new StackPanel
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    Spacing = 1,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = p.IssuedByName,
                            FontSize = 11.5,
                            FontWeight = FontWeight.SemiBold,
                            Foreground = _textDarkBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        },
                        new TextBlock
                        {
                            Text = $"({issuerRoleShort})",
                            FontSize = 10.5,
                            Foreground = _textMutedBrown,
                            TextTrimming = TextTrimming.CharacterEllipsis
                        }
                    }
                };
                var cAmount = new TextBlock
                {
                    Text = ClubLogic.FormatMoney(p.Amount),
                    FontSize = 12.5,
                    FontWeight = FontWeight.Bold,
                    Foreground = p.Status == "Не оплачен" ? Brush.Parse("#9F1239") : _textDarkBrown,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var cStatus = CreatePenaltyStatusBadge(p.Status);

                Grid.SetColumn(cDate, 0);
                Grid.SetColumn(cCat, 1);
                Grid.SetColumn(cTarget, 2);
                Grid.SetColumn(cReason, 3);
                Grid.SetColumn(cIssuer, 4);
                Grid.SetColumn(cAmount, 5);
                Grid.SetColumn(cStatus, 6);

                rowGrid.Children.Add(cDate);
                rowGrid.Children.Add(cCat);
                rowGrid.Children.Add(cTarget);
                rowGrid.Children.Add(cReason);
                rowGrid.Children.Add(cIssuer);
                rowGrid.Children.Add(cAmount);
                rowGrid.Children.Add(cStatus);

                rowsHost.Children.Add(new Border
                {
                    Background = idx % 2 == 0 ? Brushes.White : Brush.Parse("#FAF7F4"),
                    BorderBrush = Brush.Parse("#EFE7DE"),
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = rowGrid
                });
            }
        }

        filterCombo.SelectionChanged += (_, _) =>
        {
            _penaltyStatusFilter = filterCombo.SelectedItem?.ToString() ?? "Все";
            PopulateRows();
        };

        PopulateRows();
        return grid;
    }

    private void OpenIssuePenaltyModal(
        string issuerRole,
        string? defaultRiderName = null,
        string? defaultTarget = null,
        string? defaultCategory = null)
    {
        bool isZootechPenalty = issuerRole == "Главный берейтор-зоотехник";

        var box = new StackPanel { Spacing = 12 };
        box.Children.Add(CreateModalHeader(
            isZootechPenalty ? "Оформление штрафа (конюшня / лошади)" : "Оформление штрафа (манеж / снаряжение)",
            isZootechPenalty
                ? "Нарушения в конюшне, кормлении, содержании или несоблюдение ветеринарных правил"
                : "Порча арендованного снаряжения, переработка времени тренировки и нарушения ТБ в манеже"));

        var riderNames = _data.Riders.Select(r => r.FullName).Distinct().OrderBy(n => n).ToList();
        if (!string.IsNullOrWhiteSpace(defaultRiderName) && !riderNames.Contains(defaultRiderName))
            riderNames.Insert(0, defaultRiderName);

        string? initialRider = !string.IsNullOrWhiteSpace(defaultRiderName)
            ? riderNames.FirstOrDefault(n => n.Equals(defaultRiderName, StringComparison.OrdinalIgnoreCase))
            : null;

        var (riderSelector, riderCombo) = CreateSearchableComboBox(
            riderNames,
            n => n,
            "Поиск клиента по ФИО...",
            initialRider);

        string[] categories = isZootechPenalty
            ? new[]
            {
                "Нарушение правил конюшни",
                "Травма / перегрузка лошади",
                "Самовольное кормление / денник",
                "Несоблюдение ветеринарных правил"
            }
            : new[]
            {
                "Порча снаряжения",
                "Задержка / переработка времени",
                "Нарушение ТБ в манеже",
                "Порча инвентаря манежа / препятствий"
            };

        int catIdx = 0;
        if (!string.IsNullOrWhiteSpace(defaultCategory))
        {
            int foundCat = Array.FindIndex(categories, c => c.Equals(defaultCategory, StringComparison.OrdinalIgnoreCase));
            if (foundCat >= 0) catIdx = foundCat;
        }

        var catCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = categories,
            SelectedIndex = catIdx
        };
        catCombo.Classes.Add("compact");

        var txtTarget = new TextBox
        {
            Text = defaultTarget ?? string.Empty,
            PlaceholderText = isZootechPenalty
                ? "Кличка лошади или код денника (например: Буран Д-01)"
                : "Инв. N снаряжения или N заказа (например: EQ-004)"
        };
        txtTarget.Classes.Add("compact");

        var txtAmount = new TextBox
        {
            Text = isZootechPenalty ? "2000" : "1500",
            PlaceholderText = "Сумма штрафа в рублях"
        };
        txtAmount.Classes.Add("compact");

        var txtReason = new TextBox
        {
            PlaceholderText = "Подробное описание нарушения..."
        };
        txtReason.Classes.Add("compact");

        var btnSave = new Button { Content = "Выписать штраф" };
        btnSave.Classes.Add("compact");
        var btnCancel = new Button { Content = "Отмена" };
        btnCancel.Classes.Add("secondary");
        btnCancel.Click += (_, _) => CloseModal();

        btnSave.Click += (_, _) =>
        {
            string riderName = riderCombo.SelectedItem?.ToString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(riderName))
            {
                ShowPopupError(riderCombo, "Выберите клиента");
                return;
            }

            if (!decimal.TryParse(txtAmount.Text?.Replace(" ", string.Empty), out decimal amount) || amount <= 0)
            {
                ShowPopupError(txtAmount, "Укажите корректную сумму больше 0");
                return;
            }

            string reason = (txtReason.Text ?? string.Empty).Trim();
            if (reason.Length < 5)
            {
                ShowPopupError(txtReason, "Опишите причину нарушения (минимум 5 символов)");
                return;
            }

            var penalty = new PenaltyItem
            {
                Id = _data.NextPenaltyId++,
                RiderName = riderName,
                IssuedByName = _data.CurrentUser.FullName,
                IssuerRole = issuerRole,
                Category = catCombo.SelectedItem?.ToString() ?? categories[0],
                Reason = reason,
                TargetObject = string.IsNullOrWhiteSpace(txtTarget.Text) ? "-" : txtTarget.Text.Trim(),
                Amount = amount,
                Status = "Не оплачен",
                CreatedAt = DateTime.Now
            };

            if (!Database.AddPenalty(penalty, out string err))
            {
                ShowToast($"Ошибка БД: {err}");
                return;
            }

            _data.Penalties.Insert(0, penalty);
            CloseModal();
            ShowToast($"Штраф для {riderName} на {ClubLogic.FormatMoney(amount)} оформлен");
            if (BtnHippodrome.Classes.Contains("active"))
                ShowHippodromePage();
            else
                ShowClubPage();
        };

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,160"),
            ColumnSpacing = 12
        };
        var fTarget = CreateFormField("Объект (лошадь / инвентарь / заказ)", txtTarget);
        var fAmount = CreateFormField("Сумма (руб.)", txtAmount);
        Grid.SetColumn(fTarget, 0);
        Grid.SetColumn(fAmount, 1);
        row.Children.Add(fTarget);
        row.Children.Add(fAmount);

        box.Children.Add(CreateFormField("Всадник / Клиент", riderSelector));
        box.Children.Add(CreateFormField("Категория нарушения", catCombo));
        box.Children.Add(row);
        box.Children.Add(CreateFormField("Причина нарушения", txtReason));
        box.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10,
            Children = { btnCancel, btnSave }
        });

        ShowModal(box);
    }

    private static Border CreatePenaltyStatusBadge(string status) => status switch
    {
        "Оплачен" => CreateBadge(status, "#E8F5E9", "#2E7D32", "#A5D6A7"),
        "Списан" => CreateBadge(status, "#EFEBE9", "#5D4037", "#BCAAA4"),
        _ => CreateBadge(status, "#FFF1F2", "#9F1239", "#FECDD3")
    };

    private static Border CreateRequestStatusBadge(string status) => status switch
    {
        "Одобрено" => CreateBadge(status, "#E8F5E9", "#2E7D32", "#A5D6A7"),
        "Отклонено" => CreateBadge(status, "#FFEBEE", "#C62828", "#EF9A9A"),
        _ => CreateBadge(status, "#FFF3E0", "#E65100", "#FFCC80")
    };
}
