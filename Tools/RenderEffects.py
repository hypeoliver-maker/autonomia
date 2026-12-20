"""Render AUTONOMIA's original sound effects from physical and statistical models.
Run with Python, numpy, scipy and soundfile. No source audio, sample packs or network.
Output is 16-bit PCM. Re-rendering retains existing Unity .meta files.
Non-grass steps and unused jump clips are 44.1 kHz exports of SoundLib.Make
from 69d2ff2 (including its original enum values and variant seeds). Keep those WAVs.
"""
from pathlib import Path
import zlib
import numpy as np
from scipy import signal
from scipy.interpolate import PchipInterpolator
import soundfile as sf

RATE = 32000
ROOT = Path(__file__).resolve().parents[1] / 'Assets/Resources/Sound'
rng = np.random.default_rng(1)


def seed(name):
    global rng
    rng = np.random.default_rng(zlib.crc32(name.encode()))


def rand(a, b):
    return rng.uniform(a, b)


def time(sec):
    return np.arange(round(sec * RATE)) / RATE


def curve(t, values):
    return PchipInterpolator(np.linspace(0, t[-1], len(values)), values)(t)


def smooth(t, hz):
    return curve(t, rng.normal(size=max(3, round(t[-1]*hz))))


def band(x, lo, hi, order=2):
    return signal.sosfilt(signal.butter(order, [lo, hi], btype='bandpass', fs=RATE, output='sos'), x, axis=0)


def unit(x):
    return x / max(np.sqrt(np.mean(x*x)), 1.e-9)


def noise(t, lo, hi, order=2):
    return unit(band(rng.normal(size=len(t)), lo, hi, order))


def mix(x, layer, at=0):
    a = round(at*RATE)
    n = min(len(x)-a, len(layer))
    if n > 0:
        x[a:a+n] += layer[:n]


def env(t, rise, decay):
    return (1-np.exp(-t/rise))*np.exp(-t/decay)


def space(x, length=.22, wet=.12, ceiling=6500):
    # Sparse early reflections and a diffuse, short tail.
    t = time(length)
    response = noise(t, 125, ceiling) * env(t,.009,length/6)
    response[:round(.009*RATE)] = 0
    response *= wet/np.linalg.norm(response)
    for lag in (.012,.023,.039,.061):
        response[int((lag+rand(0,.004))*RATE)] += rand(-.8,.8)*wet
    return x + signal.fftconvolve(x, response)[:len(x)]


def finish(x, peak=.74, tail=.035, drive=1.18):
    x = band(x, 32, 13200)
    x = np.tanh(x * drive / np.max(np.abs(x)))
    x *= peak / np.max(np.abs(x))
    n = min(len(x)//3, int(RATE*tail))
    x[-n:] *= np.linspace(1,0,n).reshape((-1,)+(1,)*(x.ndim-1))**2
    x[:32] *= np.linspace(0,1,32).reshape((-1,)+(1,)*(x.ndim-1))
    return x


def save(name, x):
    assert np.isfinite(x).all() and np.max(np.abs(x)) < 1 and np.std(x) > .003, name
    path = ROOT/(name+'.wav')
    path.parent.mkdir(parents=True, exist_ok=True)
    sf.write(path, x, RATE, subtype='PCM_16')


def formant(source, centre, width):
    # Time-dependent resonant cavities. Interpolate adjacent filter responses
    # without resetting their histories as the mouth moves.
    low, high = min(centre), max(centre)
    result = np.zeros_like(source)
    for hz in np.linspace(low, high, 5):
        b,a = signal.iirpeak(hz, hz/width, fs=RATE)
        gain = np.maximum(0, 1-np.abs(centre-hz)*4/max(high-low, .001))
        result += signal.lfilter(b,a,source)*gain
    return result


def throat(dur, pitch, vowel, size, rough, airy=.18):
    t = time(dur)
    u = t/dur
    # A glottal cycle has a rounded opening and a faster, irregular closure.
    # Pressure, airflow and pitch fluctuate independently even during one breath.
    pressure = curve(t, [0,.45,1,.91,.68,.34,0])
    f = curve(t,pitch) * (1+.022*smooth(t,38)+rough*.032*smooth(t,170))
    cycle = np.cumsum(f)/RATE
    phase = cycle % 1
    openness = np.clip(.55 + .06*smooth(t,42) + .08*u,.4,.76)
    open_part = np.minimum(1,phase/openness)
    pulse = np.sin(np.pi*open_part)**2 * (1+.52*open_part)
    pulse *= 1 + rough*(.34*np.cos(np.pi*cycle)+.18*smooth(t,118))
    excitation = np.diff(pulse,prepend=0)*RATE/np.maximum(f,60)
    rasp = noise(t,150,7300)*(1.1 + .26*smooth(t,80))
    exhale = curve(t,[0,1,.62,.3,.2,.26,.45,.28,0])
    voiced = pressure * np.clip((u-.17)*7,0,1)
    wave = excitation*voiced + rasp*(airy*pressure*(.6+pulse)+1.75*exhale)
    # First two resonances encode the vowel. Shorter vocal tracts raise the
    # resonances of the crossbowman's pinched, breathy snicker.
    a,b = vowel
    f1 = size*curve(t,[a*.71,a*.93,a*1.08,a*.95,a*.73])
    f2 = size*curve(t,[b*.89,b,b*1.03,b*.95,b*.86])
    tract = formant(wave,f1,110) + .56*formant(wave,f2,155)
    tract += .25*formant(wave, size*(2980+65*smooth(t,13)),220)
    tract += .085*formant(wave, size*(3950+75*smooth(t,25)),290)
    return .78*tract + .071*wave + .052*rasp*exhale + .235*voiced*(pulse-.36)


def voice(kind, variant):
    seed(kind+str(variant))
    warrior = kind == 'WarriorLaugh'
    archer = kind == 'CrossbowSnicker'
    player = kind in ('Hurt','Death')
    size = rand(.94,1.04) * (1 if player else 1.16 if archer else 1.09)
    p = rand(.91,1.07)
    if warrior or archer:
        x = np.zeros(len(time(1.48 if warrior else 1.08)))
        # Two pairs for the swordsman. A snort followed by a suppressed
        # descending chuckle for the archer.
        if warrior:
            pattern = [(0,.25,179,1),(.202,.243,161,.73),(.495,.243,191,.9),(.682,.31,149,.59)]
        else:
            pattern = [(0,.19,217,.39),(.129,.282,234,1),(.332,.29,162,.38)]
        tempo = (.95,1.08,1,.91)[variant]
        for start,dur,hz,level in pattern:
            f = hz*p*rand(.94,1.07)
            vowel = (rand(410,500),rand(1880,2220)) if archer else (rand(425,510),rand(1800,2100))
            syllable = throat(dur*tempo*rand(.96,1.07),[f*.96,f*1.22,f*1.03,f*.87,f*.79],
                              vowel,size,.20 if archer else .43,.39)
            mix(x,syllable*level, .049+tempo*start+rand(0,.015))
        t = time(.21 if archer else .29)
        breath = noise(t,700,4600) + .82*noise(t,360,760)
        mix(x,breath*env(t,.037,.075)*.22,tempo*(.47 if archer else .867))
    else:
        dying = kind in ('GoblinDie','Death')
        growl = kind == 'GoblinGrowl'
        dur = rand(.61,.82) if dying else rand(.42,.55) if growl else rand(.21,.32)
        x = np.zeros(len(time(dur+.31)))
        f = p*(115 if player else 104 if growl else 194)
        freq = [f*.71,f*1.24,f*.93,f*.66,f*.47] if dying else [f*.8,f*1.29,f*.95,f*.64]
        v = (470,1110) if growl else (610,1140) if player else (710,1490)
        mix(x,throat(dur,freq,v,size,.52 if player else .94,.66))
        t = time(.24)
        mix(x,noise(t,61,195)*env(t,.005,.056)*.5, .012)
        if dying:
            mix(x,noise(t,130,2100)*env(t,.005,.059)*.2,dur*.86)
    return finish(space(x,.36,.19), .75, .1, 1.23)

def thunder(variant):
    # A segmented discharge. The high frequencies arrive in sharp clusters
    # and are progressively absorbed along the more distant paths.
    seed('storm'+str(variant))
    near = variant < 2
    t = time([7.2,8.35,8.7,9.45][variant])
    x = np.zeros((len(t),2))
    bearing = [.25,-.32,-.13,.14][variant]
    def path(src, at, pan):
        offset = round(19*abs(pan))
        for ch,sgn in enumerate((-1,1)):
            lag = offset if sgn*pan < 0 else 0
            mix(x[:,ch],src*np.sqrt(1+pan*sgn),at+lag/RATE)
    # Shock fronts followed by air turbulence and ground reflection.
    for i in range(32 if near else 18):
        at = .018 if i==0 else .024+rand(0,1)**2*(.55 if near else 1.4)
        sec = time(.66)
        distance = at + (0 if near else .6)
        level = (1 if i==0 else rand(.09,.49))*np.exp(-2*at)
        hiss = noise(sec,250,rand(3600,11000)/(1+distance*5))
        blast = noise(sec,68,rand(230,540))
        body = noise(sec,32,115)
        edge = .00035 if near else .013
        slap = (1.05 if near else .21)*hiss*env(sec,edge,.029)
        slap += 1.2*blast*env(sec,edge*2,.071) + .82*body*env(sec,.006,.12)
        path(slap*level,at,bearing+rand(-.16,.16))
    # A fork can crack again after the first pressure wave.
    for at in [[.12,.52,1.12],[.08,.19,.34,.92,1.56],[.46,1.42],[.26,1.91]][variant]:
        sec = time(1.55)
        burst = noise(sec,96,460)+noise(sec,250,1760)*(.63 if near else .14)
        burst *= (.86+.27*smooth(sec,32))*env(sec,.005 if near else .04,.157)
        path(burst*rand(.32,.68)/(1+at),at,rand(-.45,.45))
    # Secondary thunderheads vary in width, timing and left/right arrival.
    for at in [.09,.29,.68,1.26] + sorted(rng.uniform(.36,t[-1]*.83,20)):
        u = at/t[-1]
        sec = time(rand(1.7,3.8))
        rumble = noise(sec,27,rand(57,86))
        rumble += .74*noise(sec,66,rand(105,174))
        rumble += (.45 if near else .25)*noise(sec,155,610)*(1-u)
        rumble *= env(sec,rand(.018,.19)+.23*u,rand(.26,.64)+.66*u)
        level = rand(.18,.53) * (1-u)**1.5
        path(level*rumble,at,rand(-.7,.7))
    for ch in range(2):
        reflections = time(2.8)
        impulse = noise(reflections,80,1700 if near else 480)*env(reflections,.05,.43)
        impulse[:round(.029*RATE)] = 0
        x[:,ch] += signal.fftconvolve(x[:,ch],impulse/np.linalg.norm(impulse))[:len(t)]*.28
    return finish(x,.85,1.38,1.57)


def loop_join(x, seconds):
    # Wrap the intro onto the tail without duplicating a sample at the seam.
    n = round(seconds*RATE)
    d = len(x)-n
    theta = np.linspace(0,np.pi/2,d)[:,None] if x.ndim==2 else np.linspace(0,np.pi/2,d)
    x[:d] = np.sin(theta)*x[:d] + np.cos(theta)*x[n:]
    x = x[:n]
    return x*(.66/np.max(np.abs(x)))


def rain():
    seed('rain')
    t = time(13)
    x = np.zeros((len(t),2))
    bed = noise(t,170,3300)
    for ch in range(2):
        x[:,ch] = (.54*bed+.61*noise(t,220,5600)+.34*noise(t,85,560))*(1+.11*smooth(t,2))
    for _ in range(1750):
        at = rand(0,13)
        s = time(.046)
        hz = rand(600,3800)
        layer = noise(s,hz*.48,hz*1.65)*env(s,.00038,rand(.002,.009))*rand(.5,3.7)
        pan = rand(-.8,.8)
        for ch in range(2):
            mix(x[:,ch],layer*(1+pan*(ch*2-1)),at)
    return loop_join(x,11.2)

# Body resonance band, friction band, fragment density, resonance family.
SURFACES = {
    'Stone':(156,3500,23,'rock'), 'Wood':(115,1700,11,'oak'),
    'Dirt':(82,1380,32,''), 'Grass':(81,4800,51,'leaf'),
    'Sand':(71,2900,83,''), 'Snow':(65,4800,49,''),
    'Glass':(225,6500,25,'glass'), 'Metal':(193,3400,8,'iron'),
    'Leaves':(99,5600,65,'leaf'), 'Water':(98,3200,39,'wet'),
    'SoftStone':(114,1840,29,'rock'), 'Clay':(92,1000,18,'wet'), 'Ore':(164,2450,25,'ore')
}


def modes(t, material, scale, duration):
    # Inharmonic bending modes of different bodies. Shorter wavelengths damp first.
    resonances = {'rock':[443,713,1190,2055,3220], 'oak':[191,352,770,1256,2160],
                  'iron':[409,981,1607,2771,4913,7780], 'glass':[1071,2270,3550,5401,8880],
                  'ore':[346,829,1271,2110,3349], 'forge':[380,913,1724,2610,3484,5423,7625]}
    x = np.zeros_like(t)
    for i,base in enumerate(resonances[material]):
        hz = base*rand(.982,1.018)*scale
        decay = duration*rand(.75,1.24)/(1+.21*i)
        x += np.sin(2*np.pi*hz*t)*env(t,.00051,decay)*rand(.55,1.08)/(1+.15*i)
    return x


def grit(x, at, span, count, hz, amount, width=1):
    for _ in range(count):
        u = rand(0,1)
        t = time(rand(.003,.019)*width)
        grain = rng.normal(size=len(t))
        freq = min(9600,hz*rand(.4,1.8))
        # Tiny dust, splinters and chips have independent masses and contact times.
        grain = signal.lfilter([1],[1,-.60],grain)
        grain *= env(t,.00028,t[-1]*.19)
        grain *= np.cos(2*np.pi*freq*t)
        mix(x,grain*amount*(1-u*.68)*rand(.23,1.05),at+span*u**1.25)


def contact(mat, action, variant):
    seed(mat+action+str(variant))
    foot, broken, place = action=='Step', action=='Break', action=='Place'
    body,hz,count,mode = SURFACES[mat]
    loose = mode in ('','leaf','wet')
    t = time(.71 if broken else .42 if foot else .49)
    scale = rand(.87,1.1)
    body *= scale
    hz *= scale
    x = np.zeros_like(t)
    tap = rand(.025,.056) if foot else .006
    # Short compression of a sole, or a heavier tool impacting the substrate.
    mix(x,noise(t,47,body*1.94)*env(t,.008 if foot else .002,.041 if foot else .034)*(.57 if foot else .82),tap)
    mix(x,noise(t,body,676)*env(t,.0016,.016)*(.24 if foot else .75),tap)
    mix(x,noise(t,240,hz)*env(t,.001 if not loose else .007,.057 if loose else .016)
        *(.22 if foot else .69),tap)
    if not loose:
        ring = .19 if mode in ('glass','iron') else .055 if mode=='oak' else .032
        mix(x,modes(t,mode,scale,ring*(.55 if foot else 1))*(.072 if foot else .22),tap)
        mix(x,noise(t,900,7400)*env(t,.00031,.006)*(.16 if foot else .6),tap)
    if foot or place:
        roll = rand(.059,.108) if foot else rand(.026,.05)
        mix(x,noise(t,60,body*2.7)*env(t,.006,.04)*(.37 if foot else .36),roll)
        mix(x,noise(t,260,hz)*env(t,.009,.038)*(.26 if loose else .09),roll)
        mix(x,noise(t,303,1640)*env(t,.018,.034)*.12,0)
    if mode=='leaf' or mat in ('Snow','Sand'):
        x += noise(t,hz*.57,hz*1.75)*env(t,.018,.08)*(.14+.066*smooth(t,85))
    if foot and loose:
        s = time(.2)
        for _ in range(7):
            mix(x,noise(s,hz*.31,hz*1.63)*env(s,.004,.018)*rand(.07,.22),rand(.01,.155))
    if mode=='wet':
        for _ in range(18 if mat=='Water' else 6):
            s = time(.041)
            f = rand(230,1940)
            pop = np.sin(2*np.pi*f*s*(1+rand(1,8)*s))*env(s,.00031,rand(.002,.009))
            mix(x,pop*rand(.08,.43),rand(.014,.24))
        x += noise(t,110,2850)*env(t,.012,.08)*.33
    density = count if broken or loose else max(3,count//4)
    grit(x,tap,.36 if broken else .175,density,hz,.44 if loose or broken else .24)
    if foot:
        # A low heel followed by flex and a soft, trailing scuff of the sole.
        # Avoid a white-noise spike on grass and snow.
        x = band(x,42,2550 if loose else 3900)
        x *= .44
        mix(x,noise(t,48,136)*env(t,.011,.036)*.34, tap*.58)
        mix(x,noise(t,145,615)*env(t,.013,.024)*.17, tap*.48)
        mix(x,noise(t,320,hz)*env(t,.021,.045)*(.085 if loose else .034),roll)
    if broken:
        # Successively lighter fragments hitting and sliding after the break.
        for i in range(11):
            a = rand(.08,.99)
            s = time(.18)
            chunk = noise(s,80,rand(300,970))*.58+noise(s,370,hz*1.27)*.72
            chunk *= env(s,.0008,rand(.009,.028))
            if not loose:
                chunk += modes(s,mode,rand(.85,1.52),.032)*.13
            mix(x,chunk*(1-a*.79)*rand(.26,.64),.02+a*a*.397)
    return finish(space(x,.225,.07 if foot else .138),.44 if foot else .75 if broken else .6,.046)


def forge(variant):
    seed('forge'+str(variant))
    t = time(1.02)
    x = modes(t,'forge',rand(.985,1.013),.245)*.42
    x += noise(t,65,278)*env(t,.0008,.042)
    x += noise(t,690,9500)*env(t,.00029,.011)*1.5
    x += .43*noise(t,142,1460)*env(t,.00052,.028)
    mix(x,modes(t,'iron',rand(.94,1.09),.055)*.14,rand(.024,.043))
    return finish(space(x,.34,.23),.79,.075)

def machine(kind):
    seed(kind)
    t = time(5.5)
    x = noise(t,52,290)*.28 + .11*noise(t,220,900)
    if kind=='Furnace':
        x *= 1+.17*smooth(t,6)
        grit(x,0,6,118,2600,.76)
        for _ in range(23):
            s = time(.082)
            pop = noise(s,600,4900)*env(s,.0004,.007)
            mix(x,pop*rand(.25,.78),rand(0,5.5))
    elif kind=='Generator':
        # Uneven ignition pulses and a muted belt driven fan.
        at = 0
        while at < 5.5:
            s = time(.165)
            mix(x,(noise(s,44,106)+.31*noise(s,130,390))*env(s,.004,.046)*.65,at)
            mix(x,noise(s,570,1800)*env(s,.001,.01)*.19,at+.013)
            at += rand(.066,.073)
        x += .23*noise(t,66,80)
    elif kind=='Pump':
        x *= .44
        at = 0
        while at < 5.5:
            s = time(.53)
            mix(x,(noise(s,70,152)+.29*noise(s,490,940))*env(s,.021,.12),at)
            mix(x,noise(s,215,1190)*env(s,.0018,.018)*.36,at+.22)
            at += rand(.355,.39)
    elif kind=='Electric':
        x = .38*x + noise(t,173,217,4)*.1 + .057*noise(t,410,1220)
        x *= .92+.06*smooth(t,2)
    else:
        # Gearbox, body resonance and cutter chatter under load.
        rate = 32 + smooth(t,6)*.8
        phase = np.cumsum(rate)/RATE
        chatter = (.53+.47*np.sin(phase*2*np.pi))**3
        x += .38*noise(t,97,135,4)+.14*noise(t,430,537,4)
        x += (.16+chatter*.22)*noise(t,440,2800)
        x += (.15+.32*chatter)*noise(t,120,450)
        x *= .93+.09*smooth(t,9)
    return loop_join(np.tanh(x*1.1),4.6)


def one_shot(kind,v):
    seed(kind+str(v))
    if kind=='Forge':
        return forge(v)
    if kind in ('WarriorLaugh','CrossbowSnicker','GoblinHurt','GoblinDie','GoblinGrowl','Hurt','Death'):
        return voice(kind,v)
    if kind=='TreeFall':
        t = time(2.84)
        x = noise(t,91,650)*env(t,.22,.46)*.51
        for _ in range(35):
            at = rand(.0,1.15)
            s = time(.24)
            crack = (noise(s,220,3600)+.46*modes(s,'oak',rand(.61,1.31),.038))*env(s,.001,.032)
            mix(x,crack*rand(.096,.43),at)
        grit(x,.1,1.46,110,2200,.65)
        mix(x,noise(t,350,4600)*env(t,.49,.59)*.66,.35)
        mix(x,noise(t,40,198)*env(t,.01,.196)*1.12,1.27)
        mix(x,contact('Wood','Break',v)*1.6,1.3)
        mix(x,contact('Leaves','Break',v)*.91,1.55)
        return finish(space(x,.56,.25),.8,.33)
    if kind in ('ChickenCluck','ChickenHurt'):
        t = time(.77)
        x = np.zeros_like(t)
        hurt = kind=='ChickenHurt'
        for i in range(2 if hurt else 2+v%2):
            s = time(.31 if hurt else rand(.109,.195))
            hz = rand(490,605)*(1.47 if hurt else 1)
            freq = curve(s,[1.34,1.15,.88,.79,.74])*hz*(1+.045*smooth(s,80))
            cycle = np.cumsum(freq)/RATE
            source = (.36*np.sin(2*np.pi*cycle)+.74*np.sin(4*np.pi*cycle)+.57*noise(s,710,3200)+.29*np.sin(6*np.pi*cycle))
            mix(x,source*env(s,.004,.079 if hurt else .029),.01+i*(.29 if hurt else .155))
        return finish(space(x),.55)
    if kind in ('Drink','Splash'):
        x = contact('Water','Break' if kind=='Splash' else 'Step',v)
        return finish(x,.63 if kind=='Splash' else .42)
    if kind=='ToolBreak':
        x = contact('Metal','Break',v)
        mix(x,contact('Wood','Hit',v),.055)
        return finish(x)
    if kind not in ('Click','Pickup','Craft'):
        raise ValueError(kind)
    t = time(.16 if kind=='Click' else .33)
    x = noise(t,160,1030)*env(t,.001,.012)*.49
    mix(x,noise(t,470,2200)*env(t,.002,.013)*.27,rand(.012,.024))
    if kind!='Click':
        mix(x,noise(t,340,2700)*env(t,.017,.041)*.29,.013)
        grit(x,.011,.078,14,1600,.19)
    if kind=='Craft':
        mix(x,contact('Wood','Place',v)*.69,.06)
    return finish(x,.27 if kind=='Click' else .43)


def sole(kind, variant):
    """One shoe rolling through grass, or two soles settling together after a fall."""
    seed(kind+str(variant))
    walk = kind == 'GrassStep'
    grass = walk or kind == 'LandGrass'
    soil = kind == 'LandDirt'
    hard = kind == 'LandHard'
    t = time(.23 if walk else .19)
    x = np.zeros_like(t)
    # A finite, noisy compression with no pitched or sub-bass impact.
    for at, level in ((.009,1), (rand(.069,.096) if walk else rand(.023,.043),rand(.52,.81))):
        pad = noise(t,150,430 if grass else 610)*env(t,.005,.024)
        pad += noise(t,390,1150 if grass else 1660)*env(t,.002,.013)*.34
        if not (grass or soil):
            pad += noise(t,980,3940)*env(t,.0009,.006)*(.55 if hard else .39)
        mix(x,pad*level,at)
    if grass:
        # Blades bend together, then slide past the sole at different rates.
        x += noise(t,810,3380)*env(t,.013,.077)*(.32+.14*smooth(t,58))
        for _ in range(25 if walk else 17):
            s = time(rand(.023,.059))
            f = rand(1150,3350)
            blade = noise(s,f*.75,f*1.52)*env(s,.002,rand(.006,.015))
            mix(x,blade*rand(.067,.20),rand(.003,.166 if walk else .108))
        grit(x,.018,.091,44,2250,.14)
    elif soil:
        x += noise(t,290,1520)*env(t,.004,.046)*.32
        grit(x,.009,.087,74,1340,.32,1.4)
    else:
        mix(x,noise(t,580,2680)*env(t,.008,.024)*.26,rand(.012,.036))
    x = band(x,136,5400 if grass else 3600,3)
    y = finish(space(x,.074,.052),.43,tail=.036)
    target = .052 if grass else .061 if soil else .068
    return y*min(1.16,target/np.std(y))


def chew(variant):
    """Short voiced n-to-open-to-closed jaw movements, with a dry bite on closure."""
    seed('chew'+str(variant))
    x = np.zeros_like(time(.66))
    for j, at in enumerate((0,rand(.176,.206),rand(.376,.423))):
        t = time(rand(.173,.193) if j<2 else .214)
        jaw = curve(t,[0,.09,.86,1,.48,.06,0,0])
        pitch = rand(126,154)*curve(t,[.93,rand(1,1.13),1,rand(.78,.97),.81])
        phase = (np.cumsum(pitch*(1+.052*smooth(t,87)))/RATE)%1
        pulse = np.sin(np.minimum(phase/.62,1)*np.pi)**2
        air = np.diff(pulse,prepend=0)*RATE/pitch + noise(t,200,4700)*1.13
        nasal = formant(air,265+55*jaw,104)
        vowel = formant(air,310+rand(295,370)*jaw,133)
        vowel += .41*formant(air,1390-325*jaw,192)
        voice = unit(1.45*nasal*(1-jaw)+vowel*jaw+.49*(pulse-.30))
        bite = np.zeros_like(t)
        grit(bite,.052,.079,76,1510,.84)
        mix(bite,noise(t,470,2750)*env(t,.008,.037)*.43,rand(.037,.061))
        bite = unit(band(bite,280,3990))
        y = voice*curve(t,[0,.43,.74,.72,.68,.85,.67,.42,0]) + bite*rand(.55,.74)
        mix(x,y*rand(.91,1.04)*(1-.095*j),at)
    return finish(space(x,.084,.048),.52,tail=.053,drive=.97)


def player_effects():
    for v in range(4):
        save(f'Grass/Step{v}',sole('GrassStep',v))
        for name in ('Land','LandHard','LandGrass','LandDirt'):
            save(f'Events/{name}{v}',sole(name,v))
        save(f'Events/Eat{v}',chew(v))


if __name__ == '__main__':
    player_effects()
    for mat in SURFACES:
        for action in ('Hit','Break','Place'):
            for v in range(4):
                save(f'{mat}/{action}{v}',contact(mat,action,v))
    for name in ('Pickup','Click','Hurt','Death','ToolBreak','Craft',
                 'Splash','TreeFall','GoblinHurt','GoblinDie','GoblinGrowl','ChickenCluck',
                 'ChickenHurt','Drink','WarriorLaugh','CrossbowSnicker','Forge'):
        for v in range(4):
            save(f'Events/{name}{v}',one_shot(name,v))
    for kind in ('Furnace','Generator','Electric','Pump','Drill'):
        save('Loops/'+kind,machine(kind))
    for v in range(4):
        save(f'Storm/Thunder{v}',thunder(v))
    save('Storm/Rain',rain())
