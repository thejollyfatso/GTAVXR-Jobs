# GTAVXR Jobs (RydeMe)

Side jobs for **GTAVXR** (GTA V in VR) story mode, each started from your phone. It's one mod (`RydeMe.dll`) with a phone contact for each job:

| Contact | Slot | Job |
|---|---|---|
| RydeMe | 40 | Rideshare: pick up a rider and drive them across town |
| RydeMeat | 41 | Food delivery: pick up a bag at a restaurant and hand it to the customer |
| TowRyde Co. | 42 | Tow truck: tow, repair, or a repair that ends in a tow |
| Madrazo Cleanup Service | 43 | A contract on one target who fights or flees |
| Madrazo Special Delivery | 44 | Clear a building full of armed guards |

You can do one job at a time. Calling a job's contact again cancels it. Jobs fail if you die, start a mission or (for most jobs) get a wanted level. Some jobs add temporary contacts from slot 45 while they're running.

It's a ScriptHookVDotNet 3 script for GTAVXR's built-in Script Host and uses game natives only.

## Status

Work in progress:

- **Tested in game:** RydeMe, RydeMeat's bag handoff, and an earlier version of the Madrazo Cleanup Service contracts all worked.
- **Untested in game:** the newer pay and tip system (v6.4.x), TowRyde Co.'s repair puzzles, the current Madrazo Cleanup Service, and Madrazo Special Delivery.

## Install

1. Add the build zip to your GTAVXR Suite profile. It contains `scripts/RydeMe.dll`. Only one version can be enabled in a profile.
2. Start the game once. The mod creates `Documents\GTAVXR Mods\RydeMe.ini` and its location files there.

## The jobs

### RydeMe (rideshare)

1. A rider is already waiting at a spot on the road nearby. Drive there and stop close to them, and they get in.
2. Drive them to the drop-off.

You can't leave the car for long, and the rider can't be out of it for long.

### RydeMeat (food delivery)

Cars only.

1. Drive to the restaurant and walk to the marker. The bag goes in your right hand, and it's hidden while you drive so it doesn't block your VR hand.
2. Drive to the customer's house, apartment, office, hotel or hospital and walk the bag to them. They take it.

### Pay and tips (RydeMe and RydeMeat)

- **Base pay** is paid as soon as you finish, by route distance:
  - RydeMe: $8 + $2 per km
  - RydeMeat: $5 + $1.50 per km
- **The tip** comes 3 seconds later and depends on your average speed and on how much damage the car took. Nothing about the scoring is shown in game.
  - **RydeMe** is the careful job: speed and care count equally. Totals are usually $22–32, capped at $60.
  - **RydeMeat** is the fast, reckless job: speed counts 90%. Totals are usually $12–42, capped at $80.
  - Only a perfect run gets the top tip.

### TowRyde Co.

1. Drive any tow truck, or go to the depot truck at the Car Impound. The job starts once you're in a tow truck.
2. A broken-down car and its owner wait somewhere 200–1500 m away. The job is randomly a tow, a repair, or a repair that ends in a tow.
3. **Repair:** at the car's front and back markers, press interact and solve a short puzzle at each: gauges, tuning, diagnosis, or all clear. Failing a puzzle turns the job into a tow, still paid as a repair job ($150–250).
4. **Tow:** hook the car up with the truck's own tow arm. The owner rides along. Deliver the car to LS Customs or the impound lot. Pay is a base amount plus a per-km rate.

### Madrazo Cleanup Service

1. You get a contract text and a description of the target: sex, age, and possibly glasses, headwear, a briefcase, or their car's colour and model.
2. A search circle shows where they are. The target may be standing, walking or driving. They may fight or flee, may be alert or unaware, and may have an armed crew ("Expect company.").
3. A temporary "Target" contact rings the target's phone. That helps you identify them, but it can spook them. Killing the wrong person costs you.
4. Each contract has a bonus objective: clean, accident or quick.
5. After the hit, meet one of Madrazo's people at a secluded spot to finish.

The pay is $1000 plus the bonus, with a time limit.

### Madrazo Special Delivery

1. Madrazo's driver waits by a vehicle 400–1500 m away. Walk up and press interact.
2. You're taken into a building with 6 guards standing their ground and 2 on patrol. Your wanted level is off until you're back out.
3. Clear the building and get back out to be paid:

   | Result | Pay |
   |---|---|
   | All guards down | $1500 |
   | Some down when you leave | $500 |
   | No usable building found | $50 |

4. While inside, temporary contacts help:
   - **Leave Site:** get out early.
   - **Target:** pulls guards stuck outside the rooms back in.

## Settings (RydeMe.ini)

One section per job:

| Section | Job |
|---|---|
| `[Settings]` | RydeMe |
| `[RydeMeat]` | RydeMeat |
| `[RydeMeTow]` | TowRyde Co. |
| `[Headhunter]` | Madrazo Cleanup Service |
| `[Tactical]` | Madrazo Special Delivery |

Each section has the contact name and slot, pay, distances and the job's options. Every setting is explained in the file. When a new version adds settings, they're appended to an existing ini and your values are kept.

## Files

These go in `Documents\GTAVXR Mods\`. They're editable, and each is written on first run if missing:

- `RydeMe.ini`, `RydeMe.log`
- `RydeMeat_locations.txt`: restaurants and delivery addresses (73 restaurants, plus houses, apartments, offices, hotels and hospitals)
- `RydeMe_meetspots.txt`: Madrazo meeting spots and the driver's waiting spots
- `RydeMe_buildings.txt`: Special Delivery buildings

## Building from source

Compile against an **unsigned** ScriptHookVDotNet3.dll 3.6.0 and the .NET Framework 4.8 reference assemblies. `Locations.cs`, `MeetSpots.cs` and `Buildings.cs` are generated from the three `.txt` files as C# string constants.

```
A=<4.8-api>
mcs -sdk:4.5 -nostdlib -target:library -optimize+ -define:HANDOFF -r:$A/mscorlib.dll -r:$A/System.dll -r:$A/System.Core.dll -r:$A/System.Windows.Forms.dll -r:$A/System.Drawing.dll -r:ScriptHookVDotNet3.dll -out:RydeMe.dll Core.cs RideJob.cs FoodJob.cs TowJob.cs HuntJob.cs TacJob.cs RepairPuzzles.cs Locations.cs MeetSpots.cs Buildings.cs
```

## Credits

- The phone contact code is adapted from [iFruitAddon2](https://github.com/Bob74/iFruitAddon2) by Bob74 (MIT License).
- Location data comes from:
  - DurtyFree's gta-v-data-dumps
  - qb-houserobbery and qb-apartments
  - Working Drive Thrus by NotCrunchyTaco
  - FoodShops by justalemon (MIT)
