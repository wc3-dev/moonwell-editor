gg_snd_RainOfFireLoop1 = nil
gg_snd_RainOfFireTarget1 = nil
gg_snd_RainOfFireTarget2 = ""

function InitSounds()
gg_snd_RainOfFireLoop1 = CreateSound("Abilities/Spells/Demon/RainOfFire/RainOfFireLoop1.flac", false, true, true, 0, 0, "SpellsEAX")
SetSoundParamsFromLabel(gg_snd_RainOfFireLoop1, "RainOfFireLoop")
SetSoundDuration(gg_snd_RainOfFireLoop1, 4000)
SetSoundVolume(gg_snd_RainOfFireLoop1, 127)
gg_snd_RainOfFireTarget1 = CreateSound("Abilities/Spells/Demon/RainOfFire/RainOfFireTarget1.flac", false, true, true, 0, 0, "SpellsEAX")
SetSoundParamsFromLabel(gg_snd_RainOfFireTarget1, "StarfallTarget")
SetSoundDuration(gg_snd_RainOfFireTarget1, 3000)
SetSoundVolume(gg_snd_RainOfFireTarget1, 127)
gg_snd_RainOfFireTarget2 = "StarfallTarget"
end
