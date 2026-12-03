using System;
using Vetanova.Economy;

// Average outcome of a day 2 (stand already built) for each price and cup count.
var config = EconomyConfig.CreateDefault();
const int Runs = 200;

foreach (var location in config.Locations)
{
    Console.WriteLine($"\n== {location.Id} ==  (avg over {Runs} days: profit / cups sold / happy% / missed)");
    Console.Write("price\\cups");
    int[] cupOptions = { 10, 20, 30, 40, 50 };
    foreach (int c in cupOptions) Console.Write($"{c,22}");
    Console.WriteLine();

    for (int price = 1; price <= 7; price++)
    {
        Console.Write($"{price,10}");
        foreach (int cups in cupOptions)
        {
            double profit = 0, sold = 0, happy = 0, missed = 0;
            for (int seed = 1; seed <= Runs; seed++)
            {
                var state = GameState.CreateNew(config, seed);
                state.StandBuilt = true;
                var r = new DaySimulation(config, state, new DayPlan { LocationId = location.Id, Price = price, Cups = cups }).RunToEnd();
                profit += r.OperatingProfit; sold += r.CupsSold; happy += r.HappyPercent; missed += r.MissedCustomers;
            }
            Console.Write($"{profit / Runs,8:0} /{sold / Runs,3:0} /{happy / Runs,4:0}% /{missed / Runs,3:0}");
        }
        Console.WriteLine();
    }
}
