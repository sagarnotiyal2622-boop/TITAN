# TITAN interface

Graphite glass adds contrast behind ice-white text. Emerald marks normal interactions. Advanced mode uses controlled crimson and gold, with white highlights where energy concentrates.

## Energy core

Both renderers embed `src/Titan.Core/Energy.hlsl`. A convex lens carries a split T, two stepped vanes and an interrupted emerald ring. The emblem follows the gaze behind a fixed highlight. Speech amplitude changes the inner rim, and the outer meter follows the recent audio samples.

Advanced mode opens a luminous angular eye. Sixteen faceted plates harden from the outside toward the iris. Branches of electrical light cross the surrounding rings as the score rises, then fade at the end of the transformation. Reduced motion skips the discharge.

`TitanMode.Asked` handles direct commands. The service broadcasts `titanMode` to hold or release the transformation. Temporary reasoning uses the `deep` and `close` events, which respect a manual hold.

## Sound and assets

`assets/cues.json` supplies the timing shared by `Oculus.cs` and `scripts/score.py`. The standard motif climbs from G to D. A double bass pulse, stereo crackle and short glass harmonics accompany the transformation. A descending motif signals the return to standard mode. The compact shell uses `Synth.cs`.

`scripts/icon.py` generates the Windows icon and phone SVG from a common outline. The audio generator uses NumPy and SciPy. All interface sounds are synthesized at 48 kHz.
