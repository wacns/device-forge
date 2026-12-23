# What must pass before a release

A release goes out only when every line below passed on the exact code being released. "Passed" means by simulated
fingers: touches queued in the Input System at screen positions. Calling a button's action, or sending it a click event
from code, does not count: that is how v0.2.0 shipped with a lesson nobody could finish by touch.

## By touch, at phone, phone-min, phone-notch and tablet size
1. First launch: the whole lesson, from the missing radio to the last step, twice: with the hand's own targets, and
   with other choices (each body, each price, each batch, accept and ask more).
2. "New company" from the title and from the menu: the same start, no form before the first lesson is finished.
3. The three years 2000 to 2002 played through to the ending, then "Keep playing", then a new company.
4. Every screen, tab, sheet and button at least once. The run lists the controls it never touched; each one left needs
   a reason.
5. Every event card: every choice. Deals: accept, ask, decline. Prototype, launch, restock, price change, hire, move.
6. Rough hands: double taps, taps beside the target, taps during animations, two fingers, a swipe that starts on a
   button, a finger that leaves the screen.
7. Leaving and coming back, and a killed app, at every lesson step and on every screen. An old save of each earlier version.
8. Never the same lesson step twice in a row, and never 20 seconds in which no touch changes anything.

## On an iPhone simulator
9. First launch and the whole lesson, without a crash, an exception or a missing picture.

## Always
10. Rules tests, the screenshot run at every size, and no layout warnings on phone.

The release notes name anything that was not tested. LiveContainer and a real finger cannot be simulated here.
