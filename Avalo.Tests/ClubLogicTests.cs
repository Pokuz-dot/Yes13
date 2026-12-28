using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Avalo;

namespace Avalo.Tests;

public class ClubLogicTests
{
    [Fact]
    public void Test1_StandardSessionCostAndOrderTotal_CalculatedCorrectly()
    {
        Assert.Equal(1500m, ClubLogic.CalculateSessionCost(45, hasTrainer: false, discountRate: 0m));
        Assert.Equal(2500m, ClubLogic.CalculateSessionCost(45, hasTrainer: true, discountRate: 0m));
        Assert.Equal(4000m, ClubLogic.CalculateSessionCost(90, hasTrainer: true, discountRate: 0m));
        Assert.Equal(4500m, ClubLogic.CalculateSessionCost(135, hasTrainer: false, discountRate: 0m));

        Assert.Equal("ПР23-КСК-2026-00042", ClubLogic.FormatOrderNumber(2026, 42));

        var order = new RidingOrder
        {
            Id = 1,
            OrderNum = ClubLogic.FormatOrderNumber(2026, 42),
            RiderName = "Кузнецов Артём Олегович",
            RiderDiscount = 0m,
            OrderDate = new DateTime(2026, 11, 25, 14, 0, 0),
            Status = ClubLogic.OrderStatuses.Booked
        };

        ClubLogic.AddSessionItem(order, new RidingSessionItem
        {
            Id = 1,
            HorseId = 1,
            HorseName = "Буцефал",
            DurationMinutes = 45,
            HasTrainer = false,
            SessionDateTime = order.OrderDate
        }, horseReadyForTraining: true, existingHorseDailyMinutes: 0);

        ClubLogic.AddSessionItem(order, new RidingSessionItem
        {
            Id = 2,
            HorseId = 2,
            HorseName = "Гроза",
            DurationMinutes = 90,
            HasTrainer = true,
            SessionDateTime = order.OrderDate.AddHours(1)
        }, horseReadyForTraining: true, existingHorseDailyMinutes: 0);

        Assert.Equal(2, order.Items.Count);
        Assert.Equal(1500m, order.Items[0].ItemCost);
        Assert.Equal(4000m, order.Items[1].ItemCost);
        Assert.Equal(5500m, order.TotalPrice);
    }

    [Fact]
    public void Test2_DiscountsTrainerSurchargeAndPenalties_AppliedCorrectly()
    {
        Assert.Equal(5m, ClubLogic.GetDiscountForSkill("Любитель"));
        Assert.Equal(10m, ClubLogic.GetDiscountForSkill("Опытный всадник"));
        Assert.Equal(15m, ClubLogic.GetDiscountForSkill("Спортсмен (конкур)"));
        Assert.Equal(20m, ClubLogic.GetDiscountForSkill("Льготный / Безлимит"));

        Assert.Equal(3600m, ClubLogic.CalculateSessionCost(90, hasTrainer: true, discountRate: 10m));
        Assert.Equal(2125m, ClubLogic.CalculateSessionCost(45, hasTrainer: true, discountRate: 15m));
        decimal withTrainer = ClubLogic.CalculateSessionCost(90, hasTrainer: true, discountRate: 20m);
        decimal withoutTrainer = ClubLogic.CalculateSessionCost(90, hasTrainer: false, discountRate: 20m);
        Assert.Equal(3200m, withTrainer);
        Assert.Equal(2400m, withoutTrainer);
        Assert.Equal(800m, withTrainer - withoutTrainer);

        var penalties = new List<PenaltyItem>
        {
            new() { Id = 1, RiderName = "Соколов Дмитрий Андреевич", Amount = 1000m, Status = "Не оплачен" },
            new() { Id = 2, RiderName = "Соколов Дмитрий Андреевич", Amount = 1500m, Status = "Не оплачен" },
            new() { Id = 3, RiderName = "Соколов Дмитрий Андреевич", Amount = 2500m, Status = "Оплачен" },
            new() { Id = 4, RiderName = "Волкова Мария Игоревна", Amount = 1200m, Status = "Не оплачен" }
        };

        Assert.Equal(2500m, ClubLogic.CalculateUnpaidPenaltiesTotal(penalties, "Соколов Дмитрий Андреевич"));
    }

    [Fact]
    public void Test3_OrderFsm_ValidTransitionChain_Succeeds()
    {
        var order = new RidingOrder
        {
            Id = 10,
            OrderNum = ClubLogic.FormatOrderNumber(2026, 10),
            RiderName = "Волкова Мария Игоревна",
            Status = ClubLogic.OrderStatuses.Booked
        };

        ClubLogic.TransitionOrderStatus(order, ClubLogic.OrderStatuses.Saddled, horseReadyForTraining: true);
        Assert.Equal(ClubLogic.OrderStatuses.Saddled, order.Status);

        ClubLogic.TransitionOrderStatus(order, ClubLogic.OrderStatuses.InArena, horseReadyForTraining: true);
        Assert.Equal(ClubLogic.OrderStatuses.InArena, order.Status);

        ClubLogic.TransitionOrderStatus(order, ClubLogic.OrderStatuses.Completed, horseReadyForTraining: true);
        Assert.Equal(ClubLogic.OrderStatuses.Completed, order.Status);
        Assert.True(ClubLogic.IsClosedStatus(order.Status));

        var cancelledOrder = new RidingOrder
        {
            Id = 11,
            OrderNum = ClubLogic.FormatOrderNumber(2026, 11),
            RiderName = "Морозов Илья Викторович",
            Status = ClubLogic.OrderStatuses.Saddled
        };

        ClubLogic.TransitionOrderStatus(
            cancelledOrder,
            ClubLogic.OrderStatuses.CancelledVet,
            horseReadyForTraining: false,
            cancelReason: "Ветеринарный осмотр копытного сустава");

        Assert.Equal(ClubLogic.OrderStatuses.CancelledVet, cancelledOrder.Status);
        Assert.Equal("Ветеринарный осмотр копытного сустава", cancelledOrder.CancelReason);
        Assert.True(ClubLogic.IsClosedStatus(cancelledOrder.Status));
    }

    [Fact]
    public void Test4_InvalidFsmOrClosedOrderModification_ThrowsInvalidOperationException()
    {
        var bookedOrder = new RidingOrder
        {
            Id = 20,
            OrderNum = ClubLogic.FormatOrderNumber(2026, 20),
            Status = ClubLogic.OrderStatuses.Booked
        };

        Assert.Throws<InvalidOperationException>(() =>
            ClubLogic.TransitionOrderStatus(bookedOrder, ClubLogic.OrderStatuses.Completed, horseReadyForTraining: true));

        Assert.Throws<InvalidOperationException>(() =>
            ClubLogic.TransitionOrderStatus(bookedOrder, ClubLogic.OrderStatuses.Saddled, horseReadyForTraining: false));

        var closedOrder = new RidingOrder
        {
            Id = 21,
            OrderNum = ClubLogic.FormatOrderNumber(2026, 21),
            RiderName = "Лебедева Екатерина Павловна",
            Status = ClubLogic.OrderStatuses.Completed,
            TotalPrice = 3200m
        };

        Assert.Throws<InvalidOperationException>(() =>
            ClubLogic.TransitionOrderStatus(closedOrder, ClubLogic.OrderStatuses.Booked, horseReadyForTraining: true));

        Assert.Throws<InvalidOperationException>(() =>
            ClubLogic.EnsureOrderEditable(closedOrder));

        Assert.Throws<InvalidOperationException>(() =>
            ClubLogic.AddSessionItem(closedOrder, new RidingSessionItem
            {
                HorseId = 1,
                HorseName = "Буцефал",
                DurationMinutes = 45,
                HasTrainer = false
            }, horseReadyForTraining: true));

        Assert.Throws<InvalidOperationException>(() =>
            ClubLogic.AddSessionItem(bookedOrder, new RidingSessionItem
            {
                HorseId = 1,
                HorseName = "Буцефал",
                DurationMinutes = 90,
                HasTrainer = false
            }, horseReadyForTraining: true, existingHorseDailyMinutes: 135));
    }

    [Fact]
    public void Test5_RouteSheetExportAndSha256_ConsistentAcrossCultures()
    {
        var orderDate = new DateTime(2026, 11, 25, 16, 30, 0);
        var order = new RidingOrder
        {
            Id = 30,
            OrderNum = "ПР23-КСК-2026-00030",
            RiderName = "Соколов Дмитрий Андреевич",
            RiderDiscount = 15m,
            OrderDate = orderDate,
            TotalPrice = 3400m,
            ArenaZone = "Конкурный манеж",
            Status = ClubLogic.OrderStatuses.Booked,
            Items =
            {
                new RidingSessionItem
                {
                    Id = 30,
                    OrderId = 30,
                    HorseId = 1,
                    HorseName = "Буцефал",
                    SessionDateTime = orderDate,
                    DurationMinutes = 90,
                    HasTrainer = true,
                    ItemCost = 3400m
                }
            }
        };

        string expectedRaw = "ПР23-КСК-2026-0003025.11.2026 16:30Соколов Дмитрий Андреевич3400.001";
        string expectedSha = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(expectedRaw))).ToLowerInvariant();

        var prevCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            string shaRu = ClubLogic.ComputeDocumentSha256(order.OrderNum, order.OrderDate, order.RiderName, order.TotalPrice, order.Items.Count);
            string sheetRu = ClubLogic.BuildRouteSheetText(order);

            Assert.Equal(expectedSha, shaRu);
            Assert.Contains("[ПР23-КСК-2026-00030]+[25.11.2026 16:30]+[Соколов Дмитрий Андреевич]+[3400.00]+[1]", sheetRu);
            Assert.Contains(expectedSha, sheetRu);
            Assert.Contains("АКТ ПРОВЕРКИ СНАРЯЖЕНИЯ", sheetRu);
            Assert.Contains("Инструктор по верховой езде:", sheetRu);
        }
        finally
        {
            CultureInfo.CurrentCulture = prevCulture;
        }
    }

    [Fact]
    public void Test6_DuplicatePendingRequest_DetectedForSameUser()
    {
        var day = new DateTime(2026, 12, 28, 16, 0, 0);
        var existing = new List<ClientRequestItem>
        {
            new()
            {
                Id = 1,
                UserId = 23,
                RequesterName = "Ткаченко Кирилл Александрович",
                RequestType = "Тренировка и манеж",
                HorseId = 2,
                TargetName = "Гром",
                RequestedDateTime = day,
                DurationMinutes = 90,
                Status = "На рассмотрении"
            },
            new()
            {
                Id = 2,
                UserId = 23,
                RequesterName = "Ткаченко Кирилл Александрович",
                RequestType = "Аренда снаряжения",
                TargetName = "EQ-003 Шлем тренировочный",
                EquipmentCode = "EQ-003",
                Status = "На рассмотрении"
            },
            new()
            {
                Id = 3,
                UserId = 23,
                RequesterName = "Ткаченко Кирилл Александрович",
                RequestType = "Бронь денника",
                TargetName = "Д-08 (Крыло Б)",
                Status = "На рассмотрении"
            },
            new()
            {
                Id = 4,
                UserId = 23,
                RequesterName = "Ткаченко Кирилл Александрович",
                RequestType = "Запрос скидки",
                TargetName = "Любитель",
                Status = "На рассмотрении"
            }
        };

        // Повторная заявка того же пользователя на ту же лошадь с пересекающимся временем (16:45 пересекает 16:00..17:30)
        var dupTraining = new ClientRequestItem
        {
            UserId = 23,
            RequesterName = "Ткаченко Кирилл Александрович",
            RequestType = "Тренировка и манеж",
            HorseId = 2,
            TargetName = "Гром",
            RequestedDateTime = day.AddMinutes(45),
            DurationMinutes = 45
        };
        Assert.NotNull(ClubLogic.FindDuplicatePendingRequest(existing, dupTraining));

        // Заявка того же пользователя на ту же лошадь, но сразу ПОСЛЕ окончания (17:30) — не дубль
        var nonOverlapTraining = new ClientRequestItem
        {
            UserId = 23,
            RequesterName = "Ткаченко Кирилл Александрович",
            RequestType = "Тренировка и манеж",
            HorseId = 2,
            TargetName = "Гром",
            RequestedDateTime = day.AddMinutes(90),
            DurationMinutes = 45
        };
        Assert.Null(ClubLogic.FindDuplicatePendingRequest(existing, nonOverlapTraining));

        // Другой клиент может отправить заявку на то же время на ту же лошадь
        var otherUserTraining = new ClientRequestItem
        {
            UserId = 3,
            RequesterName = "Петров Максим Игоревич",
            RequestType = "Тренировка и манеж",
            HorseId = 2,
            TargetName = "Гром",
            RequestedDateTime = day,
            DurationMinutes = 45
        };
        Assert.Null(ClubLogic.FindDuplicatePendingRequest(existing, otherUserTraining));

        // Повторное снаряжение, денник и скидка тем же пользователем — блокируются
        Assert.NotNull(ClubLogic.FindDuplicatePendingRequest(existing, new ClientRequestItem
        {
            UserId = 23,
            RequestType = "Аренда снаряжения",
            EquipmentCode = "EQ-003",
            TargetName = "EQ-003 Шлем тренировочный"
        }));
        Assert.NotNull(ClubLogic.FindDuplicatePendingRequest(existing, new ClientRequestItem
        {
            UserId = 23,
            RequestType = "Бронь денника",
            TargetName = "Д-08 (Крыло Б)"
        }));
        Assert.NotNull(ClubLogic.FindDuplicatePendingRequest(existing, new ClientRequestItem
        {
            UserId = 23,
            RequestType = "Запрос скидки",
            TargetName = "Опытный всадник"
        }));
    }

    [Fact]
    public void Test7_ConflictingPendingRequests_AutoRejectedWithApology()
    {
        var day = new DateTime(2026, 12, 28, 16, 0, 0);
        var approved = new ClientRequestItem
        {
            Id = 10,
            UserId = 3,
            RequesterName = "Петров Максим Игоревич",
            RequestType = "Тренировка и манеж",
            HorseId = 2,
            TargetName = "Гром",
            EquipmentCode = "EQ-003",
            RequestedDateTime = day,
            DurationMinutes = 90,
            Status = "Одобрено"
        };

        var sameTimeOtherHorse = new ClientRequestItem
        {
            Id = 11,
            UserId = 23,
            RequesterName = "Ткаченко Кирилл Александрович",
            RequestType = "Тренировка и манеж",
            HorseId = 1,
            TargetName = "Буцефал",
            EquipmentCode = "AUTO",
            RequestedDateTime = day,
            DurationMinutes = 45,
            Status = "На рассмотрении"
        };

        var sameHorseLaterSlot = new ClientRequestItem
        {
            Id = 12,
            UserId = 23,
            RequesterName = "Ткаченко Кирилл Александрович",
            RequestType = "Тренировка и манеж",
            HorseId = 2,
            TargetName = "Гром",
            RequestedDateTime = day.AddMinutes(90),
            DurationMinutes = 45,
            Status = "На рассмотрении"
        };

        var conflictingHorse = new ClientRequestItem
        {
            Id = 13,
            UserId = 23,
            RequesterName = "Ткаченко Кирилл Александрович",
            RequestType = "Тренировка и манеж",
            HorseId = 2,
            TargetName = "Гром",
            RequestedDateTime = day.AddMinutes(45),
            DurationMinutes = 45,
            Status = "На рассмотрении"
        };

        var conflictingEquip = new ClientRequestItem
        {
            Id = 14,
            UserId = 7,
            RequesterName = "Волкова Мария Игоревна",
            RequestType = "Аренда снаряжения",
            TargetName = "EQ-003 Шлем тренировочный",
            EquipmentCode = "EQ-003",
            RequestedDateTime = day,
            Status = "На рассмотрении"
        };

        var all = new List<ClientRequestItem>
        {
            approved,
            sameTimeOtherHorse,
            sameHorseLaterSlot,
            conflictingHorse,
            conflictingEquip
        };

        var conflicts = ClubLogic.FindConflictingPendingRequests(all, approved);
        Assert.Equal(2, conflicts.Count);
        Assert.Contains(conflicts, c => c.Request.Id == 13 && c.Apology.Contains("КСК «Аллюр» приносит извинения") && c.Apology.Contains("Гром"));
        Assert.Contains(conflicts, c => c.Request.Id == 14 && c.Apology.Contains("КСК «Аллюр» приносит извинения") && c.Apology.Contains("EQ-003"));
        Assert.DoesNotContain(conflicts, c => c.Request.Id == 11 || c.Request.Id == 12);
    }

    [Fact]
    public void Test8_FilterBySearch_FindsPartialAndPrioritizesPrefix()
    {
        var horses = new List<HorseItem>
        {
            new() { Id = 1, Nickname = "Афанасий", BreedName = "Тракененская" },
            new() { Id = 2, Nickname = "Буран", BreedName = "Будённовская" },
            new() { Id = 3, Nickname = "Фаворит", BreedName = "Орловский рысак" },
            new() { Id = 4, Nickname = "Рафаэль", BreedName = "Ганноверская" }
        };

        // Поиск "Фаво" без учёта регистра находит "Фаворит"
        var favo = ClubLogic.FilterBySearch(horses, "фаво", h => $"{h.Nickname} {h.BreedName}");
        Assert.Single(favo);
        Assert.Equal("Фаворит", favo[0].Nickname);

        // Поиск "фа" находит "Фаворит" (префикс — первым!), "Афанасий" и "Рафаэль"
        var fa = ClubLogic.FilterBySearch(horses, "фа", h => $"{h.Nickname} {h.BreedName}");
        Assert.Equal(3, fa.Count);
        Assert.Equal("Фаворит", fa[0].Nickname);

        // Поиск по двум словам (порода + кличка) и пустой поиск
        var twoWords = ClubLogic.FilterBySearch(horses, "орлов фав", h => $"{h.Nickname} {h.BreedName}");
        Assert.Single(twoWords);
        Assert.Equal("Фаворит", twoWords[0].Nickname);
        Assert.Equal(4, ClubLogic.FilterBySearch(horses, "   ", h => h.Nickname).Count);
    }

    [Fact]
    public void Test9_SqliteEmbeddedDatabase_InitializesSeedsAndPersists()
    {
        string tempDb = Path.Combine(Path.GetTempPath(), $"avalo_test_{Guid.NewGuid():N}.db");
        try
        {
            Database.UseDatabaseFile(tempDb);
            Assert.True(Database.EnsureDatabaseReady(out string summary));
            Assert.True(File.Exists(tempDb));
            Assert.Contains("таблиц: 12", summary);

            var profile = Database.Login("Pokuz", "123456", out bool dbAvailable, out string loginErr);
            Assert.True(dbAvailable);
            Assert.Equal(string.Empty, loginErr);
            Assert.NotNull(profile);
            Assert.Equal(3, profile!.RoleId);

            var data = new MockClubData();
            Assert.True(Database.LoadAll(data, out string loadErr));
            Assert.Equal(string.Empty, loadErr);
            Assert.Equal(24, data.Horses.Count);
            Assert.Equal(23, data.Users.Count);
            Assert.True(data.Requests.Count >= 32);

            var req = new ClientRequestItem
            {
                UserId = profile.Id,
                RequesterName = profile.FullName,
                RequestType = "Тренировка и манеж",
                TargetName = "Фаворит",
                HorseId = 21,
                ArenaZone = "Конкурный манеж",
                DurationMinutes = 45,
                HasTrainer = true,
                RequestedDateTime = new DateTime(2026, 12, 28, 16, 0, 0),
                EstimatedCost = 2500m,
                Comment = "Тест SQLite",
                EquipmentCode = "AUTO",
                Status = "На рассмотрении",
                CreatedAt = DateTime.Now
            };
            Assert.True(Database.AddClientRequest(req, out string addErr));
            Assert.Equal(string.Empty, addErr);
            Assert.True(req.Id >= 33);

            Assert.True(Database.UpdateClientRequestStatus(req.Id, "Отклонено", out string updErr, "КСК «Аллюр» приносит извинения: проверка"));
            Assert.Equal(string.Empty, updErr);

            var reloaded = new MockClubData();
            Assert.True(Database.LoadAll(reloaded, out _));
            var saved = reloaded.Requests.FirstOrDefault(r => r.Id == req.Id);
            Assert.NotNull(saved);
            Assert.Equal("Отклонено", saved!.Status);
            Assert.Contains("КСК «Аллюр»", saved.Comment);
        }
        finally
        {
            Database.ResetDatabasePath();
            try
            {
                if (File.Exists(tempDb))
                    File.Delete(tempDb);
            }
            catch
            {
            }
        }
    }
}
