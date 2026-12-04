using System;
using System.Linq;
using Vetanova.Economy;

// Balancing table: average result of one day for each business, location, price and
// unit count (stand already built, no competitors, no events), then the same day with
// the Builders' competitors, then a 28-day run per age band with a simple player.
//   dotnet run --project tools/EconomySim            (all tables)
//   dotnet run --project tools/EconomySim -- juice   (one business)
var config = EconomyConfig.CreateDefault();
const int Runs = 200;
string only = args.Length > 0 ? args[0] : null;

foreach (var b in config.Businesses)
{
    if (only != null && b.Id != only) continue;
    foreach (var location in config.Locations)
    {
        if (location.NeedFor(b.Id) < 0.15f) continue;
        Console.WriteLine($"\n== {b.Id} @ {location.Id} ==  (avg over {Runs} days: profit / sold / happy% / missed)");
        int[] unitOptions = b.Mode == StockMode.Service ? new[] { 0 } : new[] { b.DefaultUnits / 2, b.DefaultUnits, b.DefaultUnits * 3 / 2, b.DefaultUnits * 2 };
        Console.Write("price\\units");
        foreach (int u in unitOptions) Console.Write($"{u,24}");
        Console.WriteLine();
        int fair = (int)Math.Round(b.FairPrice);
        int step = Math.Max(1, fair / 5);
        for (int price = Math.Max(1, fair - 3 * step); price <= fair + 3 * step; price += step)
        {
            Console.Write($"{price,11}");
            foreach (int units in unitOptions)
            {
                double profit = 0, sold = 0, happy = 0, missed = 0;
                for (int seed = 1; seed <= Runs; seed++)
                {
                    var r = OneDay(config, b, location.Id, price, units, seed, AgeBand.Explorers, day: 2);
                    profit += r.OperatingProfit; sold += r.CupsSold; happy += r.HappyPercent; missed += r.MissedCustomers;
                }
                Console.Write($"{profit / Runs,9:0} /{sold / Runs,4:0} /{happy / Runs,4:0}% /{missed / Runs,3:0}");
            }
            Console.WriteLine();
        }
    }
}

Console.WriteLine("\n== Competition (Builders, day 8: cheap + premium) at the default plan ==");
foreach (var b in config.Businesses)
{
    double alone = 0, rivals = 0, lost = 0;
    for (int seed = 1; seed <= Runs; seed++)
    {
        alone += OneDay(config, b, b.DefaultLocation, b.DefaultPrice, b.DefaultUnits, seed, AgeBand.Explorers, 2).OperatingProfit;
        var r = OneDay(config, b, b.DefaultLocation, b.DefaultPrice, b.DefaultUnits, seed, AgeBand.Builders, 8);
        rivals += r.OperatingProfit; lost += r.LostToCompetitor;
    }
    Console.WriteLine($"{b.Id,-8} alone {alone / Runs,6:0}   with rivals {rivals / Runs,6:0}   lost to rivals {lost / Runs,4:0}");
}

Console.WriteLine("\n== 28-day career per age band (juice first, then the best unlocked business) ==");
foreach (AgeBand band in Enum.GetValues(typeof(AgeBand)))
{
    double coins = 0, level = 0, xp = 0, eventsSeen = 0;
    var levelDay = new double[9];
    for (int seed = 1; seed <= 50; seed++)
    {
        var s = GameState.CreateNew(config, seed, band);
        for (int d = 0; d < 28; d++)
        {
            var b = config.Businesses.Where(x => Progression.IsBusinessUnlocked(config, s, x.Id) && (s.GetBusiness(x.Id).Built || s.Coins >= x.SetupCost + x.DefaultUnits * x.UnitCost + 20))
                                     .OrderByDescending(x => x.UnlockLevel).First();
            var plan = new DayPlan { BusinessId = b.Id, LocationId = b.DefaultLocation, Price = b.DefaultPrice, Cups = b.DefaultUnits };
            plan.Cups = Math.Max(0, Math.Min(plan.Cups - s.GetBusiness(b.Id).StockOnHand, PlanRules.MaxAffordableUnits(config, s, plan)));
            var r = new DaySimulation(config, s, plan).RunToEnd();
            eventsSeen += r.EventIds.Count;
            if (r.LevelUp > 0) levelDay[r.LevelUp] += s.Day;
        }
        coins += s.Coins; level += s.Level; xp += s.Xp;
    }
    Console.WriteLine($"{band,-9} coins {coins / 50,6:0}  level {level / 50,4:0.0}  xp {xp / 50,5:0}  events {eventsSeen / 50,4:0.0}  avg day reaching L2..L6: "
        + string.Join(" ", Enumerable.Range(2, 5).Select(l => (levelDay[l] / 50).ToString("0.0"))));
}

static DayResult OneDay(EconomyConfig config, BusinessConfig b, string location, int price, int units, int seed, AgeBand band, int day)
{
    var state = GameState.CreateNew(config, seed, band);
    state.Level = 8;
    state.Day = day;
    var mine = state.GetBusiness(b.Id);
    mine.Built = true;
    mine.DaysOpen = day - 1;
    mine.LastPrice = price;
    state.ActiveEvents.Add(new ActiveEvent { EventId = "none", StartDay = day, EndDay = day }); // blocks random events
    state.Ledger.Add(0, 0, LedgerCategory.StartingMoney, 1000);
    return new DaySimulation(config, state, new DayPlan { BusinessId = b.Id, LocationId = location, Price = price, Cups = units }).RunToEnd();
}
