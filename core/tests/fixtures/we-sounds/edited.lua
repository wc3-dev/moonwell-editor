gg_snd_TestLoop = nil
gg_snd_RainOfFireTarget1 = nil
gg_snd_TestMusic = ""
gg_snd_testtone = nil
gg_snd_AllianceBattleMarch = ""

function InitSounds()
gg_snd_TestLoop = CreateSound("Abilities/Spells/Demon/RainOfFire/RainOfFireLoop1.flac", true, true, true, 11, 22, "HeroAcksEAX")
SetSoundParamsFromLabel(gg_snd_TestLoop, "RainOfFireLoop")
SetSoundDuration(gg_snd_TestLoop, 4000)
SetSoundChannel(gg_snd_TestLoop, 22)
SetSoundVolume(gg_snd_TestLoop, 100)
SetSoundPitch(gg_snd_TestLoop, 1.5)
SetSoundDistances(gg_snd_TestLoop, 700.0, 2900.0)
SetSoundDistanceCutoff(gg_snd_TestLoop, 2800.0)
gg_snd_RainOfFireTarget1 = CreateSound("Abilities/Spells/Demon/RainOfFire/RainOfFireTarget1.flac", false, true, true, 127, 127, "SpellsEAX")
SetSoundParamsFromLabel(gg_snd_RainOfFireTarget1, "StarfallTarget")
SetSoundDuration(gg_snd_RainOfFireTarget1, 3000)
SetSoundVolume(gg_snd_RainOfFireTarget1, 127)
SetSoundPitch(gg_snd_RainOfFireTarget1, 2.0)
SetSoundDistances(gg_snd_RainOfFireTarget1, 100000.0, 100000.0)
SetSoundDistanceCutoff(gg_snd_RainOfFireTarget1, 100000.0)
gg_snd_TestMusic = "StarfallTarget"
gg_snd_testtone = CreateSound("war3mapImported/testtone.wav", false, false, false, 0, 0, "DefaultEAXON")
SetSoundDuration(gg_snd_testtone, 1000)
SetSoundChannel(gg_snd_testtone, 0)
SetSoundVolume(gg_snd_testtone, 127)
SetSoundPitch(gg_snd_testtone, 1.0)
gg_snd_AllianceBattleMarch = "AllianceBattleMarch"
end
