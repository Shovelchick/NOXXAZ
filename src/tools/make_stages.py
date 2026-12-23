"""Authoring source for the five stage layouts. Run to rewrite Content/Stages/*.json.

X is the pilot's left, so positive X is on the left of the screen. Each entry in a
layout is placed by hand at a distance (Z) along the stage.
"""
import json, pathlib

OUT = pathlib.Path(__file__).resolve().parent.parent / "Noxxaz/Content/Stages"

def wall(z, x, w, lo, hi): return ("wall", dict(z=z, gapX=x, gapWidth=w, gapBottom=lo, gapTop=hi))
def e(kind, z, x, y=0): return ("spawn", dict(z=z, kind=kind, x=x, y=y))
def T(z, x): return e("Turret", z, x)
def R(z, x): return e("Rocket", z, x)
def F(z, x): return e("FuelTank", z, x)
def A(z, x): return e("Dish", z, x)
def D(z, x, y): return e("Drone", z, x, y)
def G(z, x, y): return e("Fighter", z, x, y)
def M(z, x, y): return e("Mine", z, x, y)
def pair(kind, z, x): return [kind(z, x), kind(z, -x)]
def vee(z, y, kind=D): return [kind(z, 0, y), kind(z + 3, 3, y), kind(z + 3, -3, y)]
def line(kind, z, x, n=3, step=4): return [kind(z + i * step, x) for i in range(n)]

def stage(number, title, theme, length, speed, walled, boss, intro, *items):
    flat = []
    for it in items:
        flat += it if isinstance(it, list) else [it]
    data = dict(number=number, title=title, theme=theme, length=length, scrollSpeed=speed,
                walled=walled, boss=boss,
                intro=[dict(speaker=s, text=t) for s, t in intro],
                barriers=sorted((d for k, d in flat if k == "wall"), key=lambda d: d["z"]),
                spawns=sorted((d for k, d in flat if k == "spawn"), key=lambda d: d["z"]))
    (OUT / f"stage{number}.json").write_text(json.dumps(data, indent=1))

OUT.mkdir(parents=True, exist_ok=True)

stage(1, "THE TOLLGATE", "dock", 520, 8, True,
    dict(name="GATEWARDEN", model="boss1", health=30, fireInterval=1.9, volley=1),
    [("HALE", "Six mining colonies stopped answering in a single night."),
     ("HALE", "Something calling itself the Choir owns their machines now."),
     ("VOSS", "And the only road in is the Tollgate dock ring."),
     ("PIP", "Reminder: our tank is small. Theirs are large and flammable."),
     ("VOSS", "Then we drink theirs. Kestrel, launching.")],
    F(30, 3), F(36, -3), T(48, 0), wall(70, 0, 7, 2, 6), line(F, 84, 5), pair(T, 100, 4),
    vee(118, 3), R(134, -2), R(138, 2), wall(160, -4, 6, 0, 3.5), F(176, -4), A(188, 2), T(192, -2),
    pair(F, 210, 3), vee(232, 4), wall(260, 4, 6, 2.5, 6), line(R, 276, 4), line(T, 280, -4),
    F(300, 0), G(318, -3, 3), G(326, 3, 4), wall(352, 0, 16, 3.4, 6.2), F(368, 2), F(374, -2),
    pair(T, 392, 2), vee(410, 2.5), wall(440, -3, 5, 0, 3), F(456, -3), R(468, 0), R(472, 3),
    F(490, 2), F(496, -2))

stage(2, "CINDER TRENCH", "canyon", 600, 8.5, True,
    dict(name="SLAGMAW", model="boss2", health=42, fireInterval=1.8, volley=2),
    [("PIP", "Surface temperature, four hundred degrees. Do not land."),
     ("RUIZ", "Choir's running the old foundry. Turning ore into teeth."),
     ("VOSS", "How long until that trench is swarming?"),
     ("HALE", "It already is. Stay under their guns and over their walls."),
     ("VOSS", "Copy. Going in hot.")],
    F(28, -3), R(40, 3), R(44, 0), wall(66, 3, 5, 0, 3), F(82, 4), line(T, 94, 5), D(104, -2, 2),
    vee(122, 4), wall(150, -3, 5, 3, 6), F(166, -2), pair(R, 180, 3), R(186, 0), F(202, 3),
    M(216, 0, 3), M(220, 3, 2), M(224, -3, 4), wall(248, 0, 4, 1, 4), F(262, 0), G(276, 4, 2),
    G(282, -4, 4), line(T, 300, -5), F(316, 2), wall(340, 0, 16, 0, 2.6), line(F, 356, -4, 2),
    vee(376, 1.5), R(392, -4), R(396, -1), R(400, 2), wall(424, 5, 5, 2, 5), wall(454, -5, 5, 2, 5),
    pair(F, 470, 4), G(488, 0, 3), pair(T, 504, 2), F(522, 0), wall(548, 0, 16, 3.5, 6.2),
    pair(F, 566, 3))

stage(3, "THE WHITE ARRAY", "ice", 640, 9, True,
    dict(name="LODESTAR", model="boss3", health=55, fireInterval=1.5, volley=2),
    [("HALE", "The relay dishes on this moon carry the Choir's voice."),
     ("PIP", "I can hear it, Lieutenant. It is asking me to join."),
     ("VOSS", "What did you tell it?"),
     ("PIP", "That my singing is terrible and I am busy."),
     ("VOSS", "Good answer. Let's break some dishes.")],
    F(30, 2), A(44, -3), A(50, 3), wall(72, 0, 5, 3, 6), F(88, -2), D(98, 3, 3), D(102, -3, 3),
    pair(A, 118, 4), F(130, 0), wall(156, 4, 5, 0, 3), wall(184, -4, 5, 0, 3), F(198, -4),
    vee(214, 3, G), pair(F, 236, 3), line(A, 250, -5), line(T, 252, 5), wall(286, 0, 4, 2, 4.5),
    F(300, 0), M(312, -2, 2), M(316, 2, 3), M(320, -2, 4), M(324, 2, 2), F(340, 3),
    wall(366, 0, 16, 3.8, 6.2), R(380, 0), R(384, -3), R(388, 3), F(402, -2), F(408, 2),
    wall(434, -5, 4, 1, 4), G(448, 2, 4), G(452, -2, 2), F(466, 4), wall(492, 5, 4, 1, 4),
    vee(510, 2), pair(A, 530, 2), F(548, 0), wall(576, 0, 16, 0, 2.4), line(F, 592, 3),
    pair(T, 612, 4))

stage(4, "THE SHOAL", "space", 660, 9.5, False,
    dict(name="BROODHULL", model="boss4", health=70, fireInterval=1.4, volley=3),
    [("RUIZ", "Open space. No walls. Finally, room to breathe."),
     ("PIP", "Correction: energy lattices and very many rocks."),
     ("HALE", "Their mothership is hiding in the shoal. Find it."),
     ("VOSS", "And if it finds me first?"),
     ("RUIZ", "Then shoot it until it regrets looking.")],
    F(30, 0), vee(44, 3), M(60, 2, 3), M(64, -2, 3), wall(86, 0, 6, 1.5, 4.5), F(100, 3),
    G(112, -3, 2), G(116, 3, 4), F(130, -3), vee(146, 5), vee(158, 1.5), F(172, 0),
    wall(196, -4, 5, 2.5, 6), F(212, -4), M(222, -3, 4), M(226, 0, 2), M(230, 3, 4),
    vee(246, 3, G), pair(F, 270, 4), wall(296, 4, 5, 0, 3.5), F(312, 4), D(322, 0, 2), D(328, 2, 4),
    D(334, -2, 3), F(350, -1), G(362, 5, 3), G(366, -5, 3), G(370, 0, 5), F(388, 2),
    wall(414, 0, 4, 3.5, 6.2), wall(444, 0, 4, 0, 2.8), F(460, 0), vee(476, 2.5, G), F(500, -4),
    M(512, -4, 2), M(516, -1, 3), M(520, 2, 4), F(534, 4), wall(560, -3, 5, 2, 5), vee(578, 4),
    pair(F, 598, 2), G(614, 3, 2), G(618, -3, 4), F(636, 0))

stage(5, "THE CHOIR CORE", "core", 700, 10, True,
    dict(name="THE CANTOR", model="boss5", health=95, fireInterval=1.2, volley=3),
    [("HALE", "This is the source. Take it out and every colony wakes up."),
     ("PIP", "It says it has kept them safe. Quiet. Orderly."),
     ("VOSS", "Nobody asked to be quiet."),
     ("PIP", "Agreed. Lieutenant, it has been an honour to be loud with you."),
     ("VOSS", "Don't get sentimental. Throttle up.")],
    F(28, -2), F(34, 2), pair(T, 46, 4), wall(68, 4, 4, 2, 4.5), F(82, 3), R(92, -1), R(96, 2),
    wall(120, -4, 4, 0, 2.6), F(134, -3), vee(150, 4, G), F(170, 0), wall(194, 0, 16, 3.6, 6.2),
    line(R, 208, -3), line(R, 210, 3), F(224, 0), wall(250, 0, 4, 0.5, 3), F(264, 1), A(272, -4),
    A(276, 4), M(288, 0, 3), M(292, -3, 2), M(296, 3, 4), F(310, -2), wall(336, -5, 4, 3, 6),
    F(352, -4), wall(378, 5, 4, 3, 6), F(394, 4), vee(410, 2, G), pair(F, 434, 3),
    line(T, 448, 5), line(T, 450, -5), wall(484, 0, 3.5, 2, 4), F(498, 0), D(508, 3, 3),
    D(514, -3, 3), F(528, 2), wall(552, 0, 16, 0, 2.2), F(566, -2), G(578, 0, 3), G(584, 4, 4),
    G(590, -4, 2), F(606, 0), wall(630, 3, 4, 1.5, 4), F(646, 2), pair(T, 664, 3), pair(F, 680, 2))
print("ok")
