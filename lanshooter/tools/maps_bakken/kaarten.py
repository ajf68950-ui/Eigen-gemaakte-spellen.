"""Per map: wat telt als binnen (fijnere lichtkaart) en waar de panorama's voor de weerspiegeling staan.
Coordinaten zoals in Blender: x oost, y noord, z omhoog. Een nieuwe map hoeft alleen hier een regel."""
import numpy as np

def _dagbesteding(c): return (abs(c[..., 0]) < 25.75) & (abs(c[..., 1]) < 10.4) & (c[..., 2] < 3.05)
def _arena(c): return (abs(c[..., 0]) < 30.9) & (abs(c[..., 1]) < 30.9)
def _ziekenhuis(c):
    tuin = (abs(c[..., 0]) < 7.85) & (abs(c[..., 1]) < 4.85) & (c[..., 2] > -.1)
    return (abs(c[..., 0]) < 29.9) & (abs(c[..., 1]) < 17.9) & (c[..., 2] < 3.25) & ~tuin

# opvullen: beetje licht overal bij, zodat donkere hoeken speelbaar blijven.
# panos: naam -> plek; het eerste is buiten. welk: nummer van het panorama per punt (n x 3)
KAARTEN = {
    'dagbesteding': dict(binnen=_dagbesteding, panos=[('buiten', (0, -15.5, 1.7)), ('binnen', (-8, .2, 1.5)), ('bar', (16, -4.5, 1.7))],
                         welk=lambda c: np.where(_dagbesteding(c), np.where(c[..., 0] > 9, 2, 1), 0)),
    'arena': dict(binnen=_arena, panos=[('buiten', (0, 0, 1.7))], welk=lambda c: np.zeros(c.shape[:-1], int)),
    'ziekenhuis': dict(opvullen=.035, binnen=_ziekenhuis, panos=[('buiten', (-8, -24, 1.7)), ('binnen', (-6, -13.6, 1.6)), ('kelder', (0, -9, -1.7))],
                       welk=lambda c: np.where(_ziekenhuis(c), np.where(c[..., 2] < -.05, 2, 1), 0)),
}
