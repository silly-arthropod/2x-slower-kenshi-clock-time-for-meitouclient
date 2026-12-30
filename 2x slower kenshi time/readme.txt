what?

this bunch of folders contain the compiled and uncompiled versions of an simple kenshi mod made for meitouclient.
it was vibecoded in a few hours and was not fully tested.
beware i cannot give you any guarantees this mod is safe for your save games, use at your own risk, preferably on a test save.

why?

this mod aims to slow down the rate by which time passes in kenshi.
under speed 1x, a day in the game of kenshi lasts under 50 minutes.
this mod slows the day by a factor of two.
it is expected that by using this mod while playing at 1x gamespeed, an in-game day will last over an hour.
several people complained in the past about days being too short.
people had to run between towns that were near eachother, just because they didn't want the trip to take over 2 days.
considering the amount of immersion mods that exist for kenshi, it feels weird to now have a timespeed one.
what is the use of making all characters need sleep, if one can barely go from one town to another without camping midway?
kenshi suffers from a scale problem similar to that of RTS games, characters and locations seem out of scale.
however, me and several others are not satisfied in using our suspension of disbelief to imagine the world as over 4x larger.
it feels quite wrong to scale up the map in our minds by such a high magnitude, just to compensate for such a crazy rate the time flies by.
with this modification, i expect you might feel more confortable having your characters walking around, without feeling the need to rush anything.

how?

i have no idea how C# works, but i can give some insights.
first, meitouclient has a constant called SecondsPerGameHour, it is  1200 / 11 .
this means that about 1200 / 11 (roughly 109) seconds in real life must pass for kenshi to advance by 1 hour, at 1x gamespeed.
according to an ai model, constants can't be reliably changed during runtime, so this mod does a workaround.
please read the other README file inside the source code folder, the ai model left notes there that describe some of this mods limitations and how it was implemented.
finally, in order to use the mod, put the SlowGameClock folder (the one inside "mod"), inside the game's mod folder.
the FCS part of the mod is quite empty, because such modification couldn't be done via FCS, so the entire mod is inside the 2 other files.
after adding the folder sucessfully, meitou-client's meitou-launcher should be able to read the mod.
this modification may be outdated by now.
this modificication, as of late 2026, is not available on steam workshop or other mod distribution platforms.



IF YOU HAVE THE KNOWLEDGE AND THE WILL TO DO SO, PLEASE ADOPT THIS MOD OR AT LEAST IT'S CONCEPT.
THIS MOD WAS MADE BECAUSE A DEMAND EXISTED FOR IT, BUT THIS BUNCH OF FOLDERS IS NOWHERE NEAR ENOUGH TO SATISFY THIS.
I WOULD LOVE TO SEE SOMEONE DECONSTRUCTING THIS C# MESS IN ORDER TO PUBLISH, MAYBE UNDER THEIR OWN NAME, A RELIABLE AND EASY TO USE/INSTALL MOD THAT CHANGES THE SPEED OF KENSHI TIME.

THANK YOU FOR READING, HAVE FUN, AND LET'S HOPE FOR THE BEST.

- WITH LOVE, SILLY_ARTHROPOD
