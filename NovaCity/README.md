# Nova City — Unity prototype (juice stand loop)

Step 2 of the vetanova plan: a low-poly 3D "Nova City" starter district with one
playable business, the **juice stand**, in **English and Arabic (right to left)**.

References: the product plan (Notion, Draft v0.2) and the Figma file
"3D City Concept" + screens 06 Plan your stand, 07 Run the shop, 09 Day results.

## What you can do in it

1. **Welcome** – pick English or العربية, start a game (progress is saved).
2. **City** – the starter district: homes, school, park with fountain, bakery,
   toy shop, car wash, domed Islamic bank and locked downtown towers. Drag to pan,
   scroll / pinch to zoom. Tap the **Juice stand** pin (other pins say "coming soon").
3. **Plan your stand** – choose *Near the park* or *School street* (the 3D stand moves),
   set the price per cup (shows cost, profit per cup and how customers feel about it)
   and how many cups to make. The coins box shows setup, stock and what is left,
   exactly like the Figma example (120 − 50 − 30 = 40).
4. **Run the day** – 08:00 to 18:00 in about a minute (1x / 2x / 4x speed).
   People walk along the sidewalk; thirsty ones stop at the stand, buy (green or
   yellow bubble, `+3` coin pop-up) or leave (red bubble: too pricey or sold out).
   You can change the price, **Restock** (+10 cups) and **Promote** (posters, more
   passers-by) during the day. Weather (sunny, cloudy, afternoon rain) changes
   traffic and the light; the sky tints from morning to sunset.
5. **Day results** – profit with a breakdown (sales, stock, rent, posters, one-time
   setup), happy % and missed customers, a scripted **"Why?"** explanation
   (e.g. "You sold out at 15:00 and missed 8 customers. Tomorrow, try making 10 more
   cups.") and new badges. Then plan tomorrow.

## Open and run it

1. Install **Unity 6** with Unity Hub. The project was set up for **6000.3 LTS**
   (`ProjectSettings/ProjectVersion.txt`); any Unity 6 version (6000.0 or newer)
   should open it. If Hub asks to change the version, accept.
2. In Unity Hub: **Add → Add project from disk →** select the `NovaCity` folder.
3. Open it. On first open the editor creates `Assets/Scenes/NovaCity.unity`, adds it
   to Build Settings and opens it (or use the menu **Vetanova → Create Nova City scene**).
4. Set the Game view to a portrait phone size (for example 390×844 or 1080×1920),
   then press **Play**.

Pressing Play in an empty new scene also works: the game builds itself from code.

Useful menu: **Vetanova → Delete saved game** to start again from day 1.

**Input:** the prototype uses Unity's classic Input Manager. If clicks do nothing, set
*Edit → Project Settings → Player → Other Settings → Active Input Handling* to
**Input Manager (Old)** or **Both**.

### Run the tests

* In Unity: *Window → General → Test Runner → EditMode → Run All*.
* Without Unity (same tests, plain .NET 8):
  `dotnet test tools/EconomyTests` from the repository root.
* Balancing table (average profit / cups / happy % / missed for each price and cup
  count): `dotnet run --project tools/EconomySim`.

## How the code is organised

```
Assets/Scripts/
  Economy/   Vetanova.Economy  – pure C#, no Unity. All money rules. ← step 3 works here
  Text/      Vetanova.Text     – Arabic letter joining + right-to-left line ordering
  Game/      Vetanova.Game     – Unity: city, stand, people, camera, UI screens
  Editor/    Vetanova.Editor   – creates the scene on first open
Assets/Resources/
  Localization/en.txt, ar.txt  – all UI text ("key = value")
  Fonts/DejaVuSans*.ttf        – font with Latin + Arabic presentation forms
Assets/Tests/EditMode/         – NUnit tests (economy + Arabic text)
```

### Economy (for step 3)

Everything about money is in `Assets/Scripts/Economy` and has **no Unity
dependency** (`noEngineReferences: true`), so it can move to a server later, as the
plan suggests (server-authoritative, deterministic).

| File | What it holds |
|---|---|
| `EconomyConfig.cs` | Every tunable number: starting coins (120), setup (50), cost per cup (1), rent (2/day), fair price (3), customer willingness, locations' hourly traffic, weather chances, promote / restock. Plain data so it can be loaded from JSON. |
| `DayPlan.cs` | The player's plan and `PlanRules` (cost preview, price feeling, affordability). |
| `DaySimulation.cs` | One trading day, one in-game hour per tick. `GenerateArrivals()` decides who comes; `Serve()` decides each sale when the customer reaches the counter; `Finish()` pays rent, spoils leftovers, updates reputation, writes the review. `RunToEnd()` does it all at once. |
| `Customer.cs` | A visit and its outcome (bought happy / okay, too pricey, sold out). |
| `DayResult.cs` | Numbers for the results screen. |
| `DayReview.cs` | Scripted cause-and-effect tips and badges. |
| `Ledger.cs` | The business account: every coin in or out, by day, hour and category. |
| `GameState.cs` | What is saved (day, coins via ledger, reputation, badges, history). |
| `SeededRandom.cs` | Deterministic random numbers (same seed, same day on every device). |

Current customer model, deliberately simple:
passers-by per hour = location traffic × weather × reputation × promotion (±30% noise);
each is thirsty with the location's chance; each thirsty customer has a price limit
around 3.7 coins (±80%, lower on School street); price above the limit → walks
away; no cups → missed sale; otherwise buys (happy if the price is ≤ 85% of their
limit). Fresh juice spoils at the end of the day. Reputation moves toward the day's
happy % and nudges tomorrow's traffic.

Not in this prototype yet (from the plan): personal wallet vs business account,
Islamic bank (mudarabah savings, murabaha), competitors, suppliers, events beyond
weather, quests, parent account.

### Arabic and right-to-left

The UI uses uGUI `Text`, which does not join Arabic letters by itself. `Vetanova.Text`
handles it: `ArabicShaper` picks the joined letter forms (including lam-alef), and
`Bidi` orders each line right to left while keeping numbers and Latin words readable.
`LocalizedLabel` wraps a `Text`, lets Unity find the line breaks, then reorders each
line. Layout mirrors automatically in Arabic (`UiKit.Place` / `Row` measure from the
"leading" edge). Vowel marks (harakat) are dropped because uGUI cannot position them.

For production, the plan suggests TextMeshPro with an RTL plugin (for example
RTLTMPro) and a branded Arabic + Latin font; the labels can be swapped without
touching the economy code.

### Font licence

`DejaVuSans.ttf` and `DejaVuSans-Bold.ttf` are the DejaVu fonts (Bitstream Vera
licence, free to use and redistribute). See `Assets/Resources/Fonts/DejaVu-LICENSE.txt`.
