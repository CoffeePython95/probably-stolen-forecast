# Production Forecast & Water Testing

A **Probably Stolen** mod that adds overnight forecasts to three machines, plus
water testing. It is based on the ideas of the "Purifier Forecast & Water
Testing" workshop mod, extended to furnaces, hydroponics and fridges.

## Features

- **Furnace forecast** — hovering a furnace shows which metal ingots it will
  produce overnight (quantity and purity, e.g. `2× Metal Ingot: High Purity
  (+25%)`), together with the quality and efficiency breakpoints.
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
- **Water testing** — water containers with minerals show their real mineral
  content relative to the water itself.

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
- Fridge forecast tag
- Real mineral content

## Notes

- The forecasts replicate the exact overnight logic of the vanilla machines, so
  they match what actually happens after you sleep.
- Tooltip text is currently hard-coded in English.
