"""Gym modules. Run through build_catacombs.py -- --gym-only for the shared modelling tools and palette."""
random.seed(509)
iron, rim, soot, wine, verdigris = '534c46', 'c69a55', '231c1a', '772e24', '497970'
sides = (-1, 1)


def loop(c, p, a, b, depth, upright=False):
    x, y, z = p
    def point(t):
        return x+a*cos(t), y+(0 if upright else b*sin(t)), z+(b*sin(t) if upright else 0)
    for i in range(12):
        rod(c, point(i*pi/6), point((i+1)*pi/6), depth)


def vessel(x, y, z, s, c, handles=False):
    levels = [(h*s, w*s, w*s) for h,w in [(0,.065),(.024,.068),(.12,.115),(.17,.11),
              (.23,.056),(.275,.048),(.28,.067),(.297,.067),(.30,.044),(.256,.038)]]
    rings(c,(x,y,z),levels,14,noise=.025)
    tube(soot,(x,y,z+.275*s),.042*s,.008*s)
    for h,rad in [(.156,.115),(.181,.106),(.283,.069)]:
        tube(rim,(x,y,z+h*s),rad*s,.009*s,14)
    if handles:
        for d in sides:
            loop(c,(x+d*.096*s,y,z+.21*s),.042*s,.064*s,.012*s,True)


def wax(x,y,z,h):
    tube('e4c795',(x,y,z+h/2),.024,h)
    tube('a28b64',(x,y,z+.007),.046,.014,9)
    rings(fire,(x,y,z+h),[(0,.008,.008),(.023,.016,.016),(.074,.001,.002,.013,0)],7)


def bench(w,d,h):
    for i in sides:
        for j in sides:
            x,y=i*(w/2-.078),j*(d/2-.068)
            block('533323',(x,y,h/2),(.083,.084,h),.007)
            block(iron,(x,y,.068),(.091,.092,.057),.005)
        block(leather,(0,i*(d/2-.06),h-.096),(w-.072,.04,.109),.005)
        for x in (-w/2+.084,w/2-.084):
            tube(brass,(x,i*(d/2-.035),h-.094),.015,.014,7,(90,0,0))
    n=round(d/.118)
    for i in range(n):
        block(pick(oak),(0,d*((i+.5)/n-.5),h-.031),(w,d/n-.002,.062),.006,wear=.64)


def book(x,y,z,c,angle):
    for h,t,col in [(0,.018,c),(.026,.039,'b19a70'),(.052,.018,c),(.065,.008,brass)]:
        block(col,(x,y,z+h),(.152,.192,t) if h<.06 else (.05,.05,t),.004,(0,0,angle+(45 if h>.06 else 0)))


bench(1.2,.64,.65)
for x in (-.37,.32):
    rings('b4a07d',(x,.014,.65),[(0,.092,.092),(.028,.12,.12),(.031,.097,.097),(.013,.083,.083)],16)
    oval('b57334',(x,0,.697),.074,.042,.038,(0,0,28))
vessel(-.051,-.142,.65,.76,'98452a',True)
wax(.108,.136,.65,.12)
module('DiningTable')

bench(.65,.63,.64)
book(-.087,.078,.656,wine,19)
book(-.068,.064,.723,leather,-6)
wax(.18,-.16,.64,.154)
for i in range(14):
    tube(pick([brass,rim]),(r(.05,.21),r(-.045,.17),.645+i*.001),.025,.009,9)
module('GuardTable')

bench(1.1,.41,.72)
block('924e2c',(-.24,0,.746),(.51,.21,.048),.006,(0,0,8))
for i in range(5):
    rod('bbb2a1',(.04+i*.054,-.084,.737),(.05+i*.054,.121,.737),.011)
    tube(leather,(.04+i*.054,-.072,.737),.018,.092,8,(90,0,0))
for i in range(3):
    loop('ab8143',(.39,0,.738+i*.024),.091,.082,.014)
module('Workbench')

for x in (-.38,.38):
    for y in (-.117,.19):
        block(leather,(x,y,.695),(.066,.065,1.39),.006)
for i in range(4):
    z=.105+i*.4
    block(pick(oak),(0,.037,z),(.85,.34,.059),.008)
    for j in range(3 if i<3 else 2):
        vessel(-.246+j*.235,.034,z+.03,r(.62,1.06),pick(['ac613b','647660','8d664e']),i==3)
module('PantryShelf')

for d in sides:
    block(oak[0],(d*.153,0,.19),(.045,.94,.062),.006)
    for y in (-.426,.426):
        block(leather,(d*.153,y,.139),(.046,.051,.278),.004)
block('91856c',(0,0,.234),(.31,.9,.09),.028,wear=.7)
block('b0a387',(0,-.331,.30),(.26,.159,.076),.026,(0,0,5),.67)
for i in range(9):
    block(pick(['614034','794737','724532']),(0,.377-i*.053,.29+r(-.008,.01)),(.324,.062,.047),.012,(0,r(-4,4),0))
module('PrisonCot')

for i in range(3):
    for j in range(10):
        a=(j+i*.5)*pi/5
        block(pick(rock),(.248*cos(a),.248*sin(a),.041+.08*i),(.161,.11,.08),.014,(0,0,90+math.degrees(a)),.52)
tube(soot,(0,0,.143),.204,.16)
for i in range(17):
    oval(pick([fire,'572919','a03716']),(r(-.12,.12),r(-.12,.12),.23),.038,.023,.013)
for x in (-.26,.26):
    rod(iron,(x,0,.23),(x,0,.68),.018)
rod(iron,(-.29,0,.68),(.29,0,.68),.019)
loop(metal,(0,0,.541),.138,.144,.012,True)
rings('373638',(0,0,.30),[(0,.08,.08),(.092,.18,.18),(.181,.158,.158),(.204,.171,.171)],14)
tube('91532b',(0,0,.506),.138,.012)
module('CookingHearth')

for j in range(13):
    a=j*2*pi/13
    h=r(.29,.434) if j in (2,3,5) else .46
    block(pick(oak),(.135*cos(a),.065+.135*sin(a),h/2),(.067,.029,h),.004,(0,0,90+math.degrees(a)))
for z in [.044,.265]:
    tube(iron,(0,.065,z),.154,.029,14)
tube(soot,(0,.065,.30),.121,.02)
module('CrackedBarrel')

block(oak[0],(0,0,.052),(.56,.19,.1))
for x in (-.2,.2):
    block(leather,(x,0,.33),(.064,.061,.55))
    loop(iron,(x,0,.58),.054,.054,.014,True)
    for j in range(6):
        loop('71695b',(x*(.96-j*.046),.04,.535-j*.055),.016 if j%2 else .028,.039,.009,True)
    loop(iron,(x*.692,.04,.168),.054,.069,.021,True)
module('CellShackles')

for x in (-.437,.437):
    block(oak[0],(x,0,.62),(.071,.181,1.24))
    block(brass,(x,0,1.204),(.079,.189,.045))
for z in [.13,.88,1.13]:
    block(pick(oak),(0,-.037,z),(.9,.06,.085))
for i in range(5):
    x=(i-2)*.154
    h=.85+.073*(i%3)
    rings('938f83',(x,.039,.1),[(0,.001,.001),(.122,.032,.011),(h,.047,.014)],4)
    rod(brass,(x-.068,.039,h+.1),(x+.068,.039,h+.1),.019)
    rod(leather,(x,.039,h+.1),(x,.039,h+.29),.021)
    oval(rim,(x,.039,h+.298),.028,.028,.034)
module('WeaponRack')

rings('69422e',(0,0,0),[(0,.273,.246),(.405,.235,.22)],12,noise=.048)
for z in [.07,.338]:
    tube(iron,(0,0,z),.273-.08*z,.042)
for z,w,d,h in [(.447,.37,.31,.093),(.548,.21,.16,.147),(.662,.452,.183,.105)]:
    block('49474a',(0,0,z),(w,d,h),.021,wear=.42)
rings('69666a',(.204,0,.67),[(0,.083,.065),(.177,.018,.016)],9,(0,90,0))
block('8f8881',(-.017,0,.717),(.49,.19,.025),.006)
module('ForgeAnvil')

for z,w,d,h in [(.08,.98,.39,.16),(.38,.861,.312,.5),(.659,.94,.372,.088),(.757,1.025,.417,.114)]:
    block(pick(rock),(0,0,z),(w,d,h),.024,wear=.66)
block(wine,(0,0,.824),(.324,.423,.02),.004)
block(wine,(0,.213,.54),(.324,.021,.582),.006)
for x in (-.138,.138):
    block(brass,(x,.226,.544),(.017,.011,.583),.003)
block(brass,(0,.233,.565),(.14,.014,.14),.003,(0,45,0))
for x in (-.37,.34,.421):
    wax(x,.04,.815,r(.06,.206))
skull(0,.01,.834,1.46)
module('StoneAltar')

stone='a29a8c'
for z,w,h in [(.083,.54,.166),(.202,.44,.084)]:
    block(pick(rock),(0,0,z),(w,w,h),.024,wear=.7)
rings(stone,(0,0,.237),[(0,.199,.172),(.47,.129,.114),(.717,.177,.124),(.776,.067,.07)],11,noise=.12)
for i in range(5):
    rod('898275',((i-2)*.066,.118,.275),((i-2)*.032,.094,.712),.029)
for d in sides:
    oval(stone,(d*.154,0,.87),.078,.107,.166,(0,-22*d,0))
    rod(stone,(d*.195,.014,.76),(d*.034,.135,.82),.068)
stones(0,.194,.248,12,.17)
module('BrokenStatue')
oval(stone,(0,0,.121),.091,.103,.119)
block(stone,(0,.044,.089),(.129,.136,.154),.026,(0,0,9),.61)
block('b5ada2',(0,.112,.115),(.039,.042,.063))
for d in sides:
    block('655e54',(d*.038,.106,.143),(.039,.031,.013),.003)
tube('807866',(0,0,.184),.103,.033,11)
module('StatueHead')

for z,w,d,h in [(.09,.64,1.41,.18),(.284,.582,1.338,.296),(.467,.64,1.41,.081)]:
    block(pick(rock),(0,0,z),(w,d,h),.019,wear=.89)
block(soot,(0,0,.512),(.524,1.298,.012))
for d in sides:
    block('8c8271',(d*.033,d*.371,.57),(.64,.685,.114),.022,(0,0,d*5),.74)
    block('afa085',(d*.033,d*.371,.628),(.536,.59,.032),.009,(0,0,d*5))
    block(brass,(d*.033,d*.371,.654),(.147,.147,.024),.005,(0,0,45+d*5))
module('CrackedSarcophagus')

for x in (-.315,.315):
    block(pick(rock),(x,0,.682),(.128,.286,1.364),.021,wear=.72)
for z in [.148,.73,1.338]:
    block(pick(rock),(0,0,z),(.774,.293,.123),.016,wear=.7)
    if z<1:
        for x in (-.125,.125):
            vessel(x,0,z+.061,1.04,'9a6242' if x<0 else verdigris)
module('UrnNiche')

block(metal,(0,-.082,1.37),(.161,.044,.433))
rod(iron,(0,-.09,1.26),(0,.071,1.42),.033)
rings(iron,(0,.065,1.39),[(0,.048,.048),(.197,.119,.119)])
tube(brass,(0,.065,1.578),.122,.027)
for i in range(6):
    rings(fire,(r(-.07,.07),.065,1.59),[(0,.04,.04),(.092,.036,.035),(r(.17,.33),.003,.003,.035,0)],7)
module('TorchSconce')
vessel(0,0,0,1.12,'6a3823',True)
tube('98744b',(0,0,.343),.047,.048)
module('OilJug')

for x,y,z,rad in [(.15,0,0,.259),(-.28,.07,0,.157)]:
    rings(pick(rock),(x,y,z),[(0,rad,rad),(.114,rad,rad),(.166,.82*rad,.82*rad),
                             (rad*2.46,.78*rad,.78*rad)],12,noise=.078)
    for i in range(5):
        oval(pick(rock),(x+r(-.078,.078),y+r(-.065,.065),rad*2.44),rad*.34,rad*.38,r(.028,.092))
module('BrokenPillar')

rod(oak[2],(-.412,0,2.218),(.412,0,2.218),.028)
for d in sides:
    oval(brass,(d*.419,0,2.218),.042,.042,.042)
for j in range(15):
    x=(j-7)*.044
    h=1.092+.36*(1-abs(x)*3)+r(0,.139)
    block('80332a' if j not in (1,13) else 'b58b51',(x,.024*sin(j*1.52),2.21-h/2),(.049,.039,h),.005)
for w,c,y in [(.292,brass,.068),(.198,wine,.081),(.106,rim,.093)]:
    block(c,(0,y,1.67),(w,.017,w),.006,(0,45,0))
module('FadedBanner')

block('77432a',(0,0,.139),(.398,.409,.272),.064,wear=.36)
block('975838',(0,.041,.273),(.403,.281,.073),.032)
tube('968363',(0,-.163,.298),.092,.472,12,(0,90,0))
for x in (-.119,.119):
    block(leather,(x,.047,.314),(.043,.281,.016),.002)
    block(leather,(x,.207,.19),(.039,.019,.181),.003)
    block(rim,(x,.221,.214),(.059,.017,.05),.005)
    tube(leather,(x,-.163,.298),.097,.038,12,(0,90,0))
module('AbandonedPack')

block(rock[0],(0,0,.076),(1.24,.63,.152),.026,wear=.6)
for i in range(3):
    for d in sides:
        for j in range(4):
            block(pick(rock),((j-1.5)*.303,d*.261,.209+i*.157),(.302,.107,.156),.012,wear=.84)
        block(pick(rock),(d*.549,0,.209+i*.157),(.116,.424,.156),.012,wear=.84)
block('3a666b',(0,0,.365),(.995,.419,.247))
for j in range(10):
    block('78a0a0',(r(-.425,.425),r(-.176,.176),.491),(r(.04,.134),.008,.005),.001)
module('StoneCistern')

# Station hardware. All origins lie at their gameplay pivots.
for z,w,h,c in [(.016,.514,.041,metal),(.039,.482,.017,brass),(.054,.452,.024,'515352')]:
    block(c,(0,0,z),(w,w,h),.008,wear=.2)
for w,z,c in [(.276,.069,rim),(.213,.074,'204344'),(.124,.081,'79c3ac'),(.059,.086,fire)]:
    block(c,(0,0,z),(w,w,.009),.003,(0,0,45))
for x in sides:
    for y in sides:
        tube(brass,(.184*x,.184*y,.069),.018,.012,8)
module('Waystone')

block('49453f',(0,0,.063),(.319,.295,.13),.017,wear=.6)
for d in sides:
    block(iron,(0,d*.074,.203),(.138,.047,.212))
    tube(brass,(0,d*.111,.269),.042,.042,10,(90,0,0))
module('Plinth')
tube('898078',(0,0,.151),.021,.336)
tube(wine,(0,0,.327),.043,.133)
for z in [.26,.394]:
    tube(rim,(0,0,z),.046,.021)
module('Handle')

loop('f0d496',(-.109,0,.046),.073,.065,.016)
rod('edd39c',(-.041,0,.046),(.15,0,.046),.018)
for x in [.083,.143]:
    rod('dfba78',(x,0,.046),(x,.065,.046),.016)
module('Key')
block('e7d8b8',(0,0,0),(.226,.045,.268),.016)
tube(soot,(0,.029,.03),.039,.021,10,(90,0,0))
block(soot,(0,.032,-.023),(.045,.02,.079),.006)
module('Escutcheon')

for d in sides:
    block(iron,(d*.715,0,.032),(.068,1.49,.067),.01)
    block(iron,(0,d*.712,.032),(1.374,.073,.067),.009)
    for i in range(-3,4):
        tube(brass,(d*.715,i*.21,.07),.016,.009,7)
    tube(brass,(d*.392,-.64,.077),.046,.282,11,(0,90,0))
    block(metal,(d*.392,-.636,.048),(.318,.203,.044),.006)
# Dark well below the paving.
block('100d0b',(0,0,-.496),(1.51,1.51,.1))
for i in range(3):
    for d in sides:
        block(dark[i],(d*.715,0,-.084-i*.16),(.103,1.5,.161))
        block(dark[i],(0,d*.715,-.084-i*.16),(1.34,.103,.161))
module('Well')
for i in range(9):
    block(pick(oak),((i-4)*.151,0,-.011),(.149,1.36,.1),.01,wear=.45)
for d in sides:
    block(iron,(0,d*.48,.049),(1.348,.092,.032),.006)
    for i in range(-4,5):
        tube('a57d4c',(i*.151,d*.48,.068),.016,.012,7)
loop(brass,(0,.324,.068),.089,.089,.015)
module('Hatch')
for i in range(48):
    x,y=r(-.74,.74),r(-.32,.32)
    rad=r(.072,.219)
    rings(pick(rock+dark),(x,y,.008),[(-.024,rad,rad),(.07,rad,rad),(.22-y*.42,rad*.66,rad*.74)],
          7,noise=.23)
module('Scree')

rod('c39c68',(-.75,0,.143),(.75,0,.143),.011)
module('Thread')
for d in sides:
    rod('977048',(d*.75,0,.143),(d*.42,-.038,.017),.011)
    rod('977048',(d*.42,-.038,.017),(d*.215,.089,.017),.011)
    for y in (-.12,.12):
        tube(iron,(d*.735,y,.48),.087,.067,10,(0,90,0))
        tube(soot,(d*.691,y,.48),.048,.029,9,(0,90,0))
module('Snapped')
rod('a98551',(-.152,0,.48),(.152,0,.48),.017)
oval('b5ada4',(-.153,0,.48),.045,.027,.027)
module('Dart')

# Interleaved droplets break the outlines of the spills.
for name,c in [('Water','71afbc'),('Blood','8f1b18'),('Mud','694128'),('Oil','211d21'),('Chalk','d4cbb9'),('Scorch','302523')]:
    rings(c,(0,0,.008),[(0,.393,.284),(.01,.389,.274)],23,noise=.163)
    for i in range(29):
        a=r(0,2*pi)
        s=r(.015,.083)
        oval(pick([c,c,c,'a4c5c6' if name=='Water' else '68523e' if name=='Mud' else c]),
             (.39*cos(a),.276*sin(a),.012),s,s*.74,.007,n=6)
    if name in ('Water','Oil'):
        for i in range(14):
            block('adcac6' if name=='Water' else '6b6053',(r(-.26,.26),r(-.173,.173),.02),
                  (r(.026,.12),.007,.005),.001,(0,0,r(-18,20)))
    module(name)

# Separate heel, sole and a ragged smear, tinted by the track profile at runtime.
rings('eeeeee',(0,.041,0),[(0,.047,.061),(.004,.046,.057)],10,noise=.094)
block('ececec',(-.005,-.059,.002),(.072,.067,.006),.008,wear=.64)
module('Print')
for i in range(6):
    oval('eeeeee',(r(-.025,.025),r(-.041,.041),0),r(.047,.105),.016,.004,n=6)
module('Smear')
