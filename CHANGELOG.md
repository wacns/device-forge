# Changelog

Each `## vX.Y.Z` entry becomes the notes of that release (tools/release_notes.py). Add the entry for
the version in `VERSION` before running `python tools/release.py`.

## v0.3.2

Four small repairs.

- Fixed: going faster late in a week could make several weeks pass at once. Now the week simply ends sooner.
- Fixed: "First sale!" and the points and coins that fly by no longer block the buttons under them.
- Fixed: the switch "Pip's tips" shows at once that the tips are on again after "Show Pip's cards again".
- Fixed: with a thumb resting on the screen, a tap with another finger could still be lost when a new week began.

## v0.3.1

A small repair.

- Fixed: a tap could be lost when a new week began while your finger was on the button, for example on
  "Ask more" in a deal. The week now waits a moment for your finger.
- Fixed: "Show Pip's cards again" in Settings looked as if it did nothing. The button now says "Done".

## v0.3.0

The big one: a real team, real upgrades and phones up to today.

- Your developers are people now: each has a face, a name, skills, energy and a talent. Hire them, train
  them, let them rest and choose what they work on. You see them at their desks, earning research points.
- Research points are one big number at the top. Spend them on many small upgrades, or save for a
  breakthrough.
- A proper spec sheet: chip, memory, storage, screen, camera, battery, network, software and body. Two
  taps upgrade a phone, with the numbers before and after.
- The story goes on from 2000 to 2026: colour screens, cameras, touch phones, big screens and phones
  that fold. Start in 2000, or later once you know the game.
- Two new rivals, bigger buildings and more events.
- Fixed: the lesson could not be finished by touch, because the price step came back again and again. A
  company that is stuck there can go on.
- Fixed: "New company" no longer asks for a name first. Pip asks once your first phone works.
- Fixed: swipes that pressed buttons, slow presses that did nothing, screens that did not update.

## v0.2.0

The picture update: a new look, a real tutorial and an ending.

- Everything has a picture now: parts, research, people, rivals, shops, events and buttons, all drawn
  for this game. Every screen has its own colours and far fewer words. Tap a "?" for the details.
- A hands-on lesson with Pip: place the last part of your first phone, switch it on, set the price,
  launch it, read the reviews and answer your first deal. You can skip it, or play it again from
  Settings.
- Goals on the home screen, so there is always something to aim for.
- A lively garage with your team at work, which changes as you move to bigger places.
- 14 new events across 2000, 2001 and 2002, each with its own scene and choices.
- An ending after 2002: your phones on a shelf, a grade and your toughest rival. Then keep playing or
  start again. Your best phones stay on the title screen.
- Fairer scores: $1 more or less no longer changes the review by a big step, and a giant body is no
  longer a free win. In a game you already started, sales may shift a little.
- A bulk order warns you when you will not have enough boxes.

Tip: start a new company to see the lesson.

## v0.1.1

- Undo on the Bench, and a Before button: hold it to see the design as it was when you opened it.
- Battery cells you win back light up one by one, with a sound.
- Reviews show which change would help most today. "Try it" opens your next phone with that change
  made, and says what it would score and when to launch it.
- The lab reminds you to start a successor when your best seller fades.
- When a rival copies your phone, you see the two side by side and choose what to do.
- Tap four keys to make your company's own boot chime.
- The game reopens exactly where you left it, and falls back to its last good save if one is damaged.
- Kobbel no longer cuts prices until it goes bankrupt, so the cheap end of the market stays contested.
- The Android app no longer asks for any permission, internet included.

## v0.1.0

The first version made for phones.

- Every screen now fits phones, tablets and desktop windows: finger-size buttons, readable text, and
  nothing under the notch or home bar.
- The Bench works by touch: tap a part and tap a glowing cell, or drag it. Rotate and Remove are
  buttons, and explanations open with a tap.
- Big moments redrawn for phones: power-on, launch show, reviews, year-end report, Expo night and
  moving day.
- Settings for text and button size, reduced motion, vibration, sound and when the game pauses.
- The game saves by itself when you leave the app.
- Rebalanced economy, rivals and offers.
- A real app icon, and the name Solderline under it.

This is a test version of the first two years (2000-2002). It has not been tried on a real iPhone yet.

## v0.0.1

First test build of Solderline (working title DeviceForge), for trying it on real devices.

- The M1 vertical slice: all eight screens, the device bench (design a device part by part on a
  circuit board, with heat, power and cost), research, launches, sales, offers and rival makers,
  starting in 2000.
- Builds for Windows, Android and iPhone/iPad, landscape only.
- Saves stay on the device. No accounts, purchases or online features.
