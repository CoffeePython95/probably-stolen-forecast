# Forecast

A **Probably Stolen** mod that adds overnight forecasts to furnaces, hydroponics,
fridges and evaporators, plus water testing and scanner improvements. It is based
on the ideas of the "Purifier Forecast & Water Testing" workshop mod, extended to
the other machines and to a native version of the Better Scanners conveniences.

## Features

- **Furnace forecast** — hovering a furnace shows which metal ingots it will
  produce overnight (quantity and purity, e.g. `2× Metal Ingot: High Purity
  (+25%)`), together with the quality and efficiency breakpoints. The input
  items that will be consumed by the next smelt are also darkened.
- **Hydroponics forecast** — hovering a hydroponic machine shows:
  - the growth progress after the night (`12/40 → 20/40 (3 nights left)`),
  - how the water amount and purity will change,
  - the **real mineral content** of the water (as a percentage of the water
    itself, not of the whole container volume),
  - quality / performance / efficiency breakpoints.
- **Fridge forecast tag** — placing an item in a fridge adds a `[forecast]` tag
  showing the value change and which tag it will receive overnight
  (`[Forecast] Chilled (+20% value)`). The tag disappears as soon as the item is
  taken out of the fridge.
- **Aquascan overnight forecast** — scanning water that sits in a hydroponic
  shows how each substance's percentage will change overnight, green when
  improving (pollutants decrease, water/mineral increase) and red otherwise.
- **Evaporator forecast** — hovering an evaporator shows how much liquid it will
  evaporate overnight and how much it will recover into the distillate, taking
  the installed modules and power into account.
- **Plant analyser tooltip** — double-click the plant analyser to toggle its
  readout in plant tooltips: optimal nutriment range (with the water's mineral
  content now -> after the night), mineral use, water usage, contaminant
  sensitivity with the maximum safe contaminant percentage, and the growth score
  after one night. Right-click and choose Activate to open the classic detailed
  analysis window.
- **Composition bars** — the scanner readout can draw the composition as
  three-part bars: the current share in the liquid's colour, the overnight
  change in green (increase) or red (decrease), and the remainder in grey.
- **Better scanner targets** — the aquascan and composition spectrometer can be
  used on a machine to scan the liquid inside, or on a tap to sample today's tap
  water. The plant analyser can inspect a plant growing in a hydroponic, and the
  water scanners can scan wine bottles.

## Build and install

```powershell
.\build.ps1 -GameDir "E:\SteamLibrary\steamapps\common\Probably Stolen" -Install
```

Then enable and trust the mod in the game's **Mods** screen, and restart the
game. Pass `-GameDir` if the game is installed elsewhere.

## Settings

Every feature can be toggled from the mod's settings screen:

- Furnace forecast
- Hydroponics forecast
- Plant analyser tooltip
- Evaporator forecast
- Fridge forecast tag
- Real mineral content
- Aquascan overnight forecast
- Composition bars
- Better scanner targets

## Notes

- The forecasts replicate the exact overnight logic of the vanilla machines, so
  they match what actually happens after you sleep.
- Tooltip text is currently hard-coded in English.
