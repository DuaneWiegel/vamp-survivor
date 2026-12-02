'use strict';
// All art is authored here as text pixel maps and rasterised at boot.
// Each character in a row maps to a palette colour; '.' is transparent, 'O' is outline.

const PX = 3;                 // world pixels per art pixel for standard sprites
const OUTLINE = '#140b14';
const SPR = {};               // name -> sprite record
const ICON = {};              // id -> 48x48 canvas
const ICON_URL = {};          // id -> data URL (for DOM)

function rasterize(rows, pal, scale) {
  let w = 0;
  for (const r of rows) w = Math.max(w, r.length);
  const h = rows.length;
  const c = document.createElement('canvas');
  c.width = w * scale;
  c.height = h * scale;
  const x = c.getContext('2d');
  for (let j = 0; j < h; j++) {
    const row = rows[j];
    for (let i = 0; i < row.length; i++) {
      const ch = row[i];
      if (ch === '.' || ch === ' ') continue;
      const col = ch === 'O' ? (pal.O || OUTLINE) : pal[ch];
      if (!col) continue;
      x.fillStyle = col;
      x.fillRect(i * scale, j * scale, scale, scale);
    }
  }
  return c;
}

function flipCanvas(src) {
  const c = document.createElement('canvas');
  c.width = src.width; c.height = src.height;
  const x = c.getContext('2d');
  x.translate(src.width, 0);
  x.scale(-1, 1);
  x.drawImage(src, 0, 0);
  return c;
}

function silhouette(src, color) {
  const c = document.createElement('canvas');
  c.width = src.width; c.height = src.height;
  const x = c.getContext('2d');
  x.drawImage(src, 0, 0);
  x.globalCompositeOperation = 'source-in';
  x.fillStyle = color;
  x.fillRect(0, 0, c.width, c.height);
  return c;
}

function defSprite(name, frames, pal, scale = PX, fps = 6) {
  const fr = frames.map((f) => rasterize(f, pal, scale));
  const fl = fr.map(flipCanvas);
  SPR[name] = {
    frames: fr, flip: fl,
    white: fr.map((c) => silhouette(c, '#ffffff')),
    whiteFlip: fl.map((c) => silhouette(c, '#ffffff')),
    gold: null, goldFlip: null,
    w: fr[0].width, h: fr[0].height, fps,
  };
  return SPR[name];
}

function goldOf(spr, i, flipped) {
  if (!spr.gold) {
    spr.gold = spr.frames.map((c) => silhouette(c, '#ffd23f'));
    spr.goldFlip = spr.flip.map((c) => silhouette(c, '#ffd23f'));
  }
  return flipped ? spr.goldFlip[i] : spr.gold[i];
}

// ---------------------------------------------------------------- heroes
const HERO_TOP = [
  '.....OOOOO......',
  '....OHHHHHO.....',
  '...OHHHHHHHO....',
  '...OHHHSSSSO....',
  '..OHHHSSESEO....',
  '..OHHHSSSSSO....',
  '...OHHSSSSO.....',
  '....OOSSSOO.....',
  '...OCCOOOCCO....',
  '..OCCCCWCCCCO...',
  '..OCDCCWCCDCO...',
  '..OSDCCWCCDSO...',
  '...OCCCWCCCO....',
];
const HERO_LEGS = [
  ['....OCCCCCO.....', '....ODDODDO.....', '....OBBOBBO.....'],
  ['...OCCCCCCO.....', '...ODDOOODDO....', '..OBBO...OBBO...'],
  ['....OCCCCCO.....', '.....ODDDO......', '.....OBBBO......'],
];
function heroFrames() { return HERO_LEGS.map((l) => HERO_TOP.concat(l)); }

// ---------------------------------------------------------------- enemies
const ART = {
  bat: [[
    'O..............O',
    'OO............OO',
    'OMO..........OMO',
    'OMMO..O..O..OMMO',
    'OMMMOOPOOPOOMMMO',
    '.OMMMPPPPPPMMMO.',
    '..OMMPRPPRPMMO..',
    '...OOPPPPPPOO...',
    '.....OPPPPO.....',
    '......O..O......',
  ], [
    '................',
    '................',
    '......O..O......',
    '.....OPOOPO.....',
    '..OOOPPPPPPOOO..',
    '.OMMMPRPPRPMMMO.',
    'OMMMMPPPPPPMMMMO',
    'OMMO.OPPPPO.OMMO',
    'OMO...OOOO...OMO',
    'OO............OO',
  ]],
  ghoul: [[
    '................',
    '.....OOOOO......',
    '....OGGGGGO.....',
    '...OGGGGGGGO....',
    '...OGGGYGGYO....',
    '...OGGGGGGGO....',
    '...OGGDDDDGO....',
    '....OGGGGGO.....',
    '..OOTTTTTTTOOO..',
    '.OGOTTTTTTTOGGO.',
    '.OGOTTDTTTTOOGGO',
    '.OO.OTTTTTTO..OO',
    '....OTTTTTTO....',
    '....ODDOODDO....',
    '....OGGOOGGO....',
    '....OOO..OOO....',
  ], [
    '................',
    '.....OOOOO......',
    '....OGGGGGO.....',
    '...OGGGGGGGO....',
    '...OGGGYGGYO....',
    '...OGGGGGGGO....',
    '...OGGDDDDGO....',
    '....OGGGGGO.....',
    '..OOTTTTTTTOOO..',
    '.OGOTTTTTTTOGGO.',
    '.OGOTTDTTTTOOGGO',
    '.OO.OTTTTTTO..OO',
    '....OTTTTTTO....',
    '...ODDO..ODDO...',
    '...OGGO..OGGO...',
    '...OOO....OOO...',
  ]],
  skeleton: [[
    '................',
    '.....OOOOOO.....',
    '....OWWWWWWO....',
    '....OWWKWWKO....',
    '....OWWKWWKO....',
    '....OWWWWWWO....',
    '.....OWOWOWO....',
    '......OOOOO.....',
    '....OOWWWWOO....',
    '...OWOGWWGOWO...',
    '...OWOWWWWOWO...',
    '...OO.OGGO.OO...',
    '......OWWO......',
    '.....OWOOWO.....',
    '.....OWOOWO.....',
    '....OOO..OOO....',
  ], [
    '................',
    '.....OOOOOO.....',
    '....OWWWWWWO....',
    '....OWWKWWKO....',
    '....OWWKWWKO....',
    '....OWWWWWWO....',
    '.....OWOWOWO....',
    '......OOOOO.....',
    '....OOWWWWOO....',
    '...OWOGWWGOWO...',
    '...OWOWWWWOWO...',
    '...OO.OGGO.OO...',
    '......OWWO......',
    '....OWO..OWO....',
    '....OWO..OWO....',
    '...OOO....OOO...',
  ]],
  wraith: [[
    '................',
    '.....OOOOOO.....',
    '....OLLLLLLO....',
    '...OLLLLLLLLO...',
    '...OLLLKKLKKO...',
    '...OLLLKKLKKO...',
    '...OLLLLLLLLO...',
    '..OLLLLLKKLLLO..',
    '..OLBLLLKKLLBO..',
    '..OLBLLLLLLLBO..',
    '..OLLBLLLLLBLO..',
    '..OLLLLLLLLLLO..',
    '..OLLBLLLLBLLO..',
    '..OLOLLOOLLOLO..',
    '..OO.OO..OO.OO..',
    '................',
  ], [
    '................',
    '.....OOOOOO.....',
    '....OLLLLLLO....',
    '...OLLLLLLLLO...',
    '...OLLLKKLKKO...',
    '...OLLLKKLKKO...',
    '...OLLLLLLLLO...',
    '..OLLLLLKKLLLO..',
    '..OLBLLLKKLLBO..',
    '..OLBLLLLLLLBO..',
    '..OLLBLLLLLBLO..',
    '..OLLLLLLLLLLO..',
    '..OLBLLLLLLBLO..',
    '..OOLLOLLOLLOO..',
    '...OO.OO.OO.O...',
    '................',
  ]],
  werewolf: [[
    '................',
    '...O......O.....',
    '..OFO....OFO....',
    '..OFFOOOOFFO....',
    '..OFFFFFFFFO....',
    '..OFFFFEFFEFO...',
    '..OFFFFFFFFFOO..',
    '...OFFFFWDWFFO..',
    '...OOFFFFFFOO...',
    '..OFFFDDFFFFO...',
    '.OFFOFDDFFOFFO..',
    '.OWO.OFFFFO.OWO.',
    '.....OFFFFO.....',
    '....OFFOOFFO....',
    '....OFO..OFO....',
    '...OWWO..OWWO...',
  ], [
    '................',
    '...O......O.....',
    '..OFO....OFO....',
    '..OFFOOOOFFO....',
    '..OFFFFFFFFO....',
    '..OFFFFEFFEFO...',
    '..OFFFFFFFFFOO..',
    '...OFFFFWDWFFO..',
    '...OOFFFFFFOO...',
    '..OFFFDDFFFFO...',
    '.OFFOFDDFFOFFO..',
    '.OWO.OFFFFO.OWO.',
    '.....OFFFFO.....',
    '...OFFO..OFFO...',
    '...OFO....OFO...',
    '..OWWO....OWWO..',
  ]],
  cultist: [[
    '................',
    '......OOOO......',
    '.....ORRRRO.....',
    '....ORRRRRRO....',
    '....ORKKKKRO....',
    '....ORKYKYRO..O.',
    '....ORKKKKRO.OYO',
    '...ORRRRRRRRO.OO',
    '..ORRRDRRRRRROSO',
    '..ORRRDRRRRRSSSO',
    '..ORRRDRRRRRRO.O',
    '..ORRRDRRRRRRO.O',
    '..ORRRDRRRRRRO.O',
    '..ORRRDRRRRRRO.O',
    '...ORRRRRRRRO..O',
    '....OOOOOOOO....',
  ], [
    '................',
    '......OOOO......',
    '.....ORRRRO.....',
    '....ORRRRRRO....',
    '....ORKKKKRO....',
    '....ORKYKYRO..O.',
    '....ORKKKKRO.OYO',
    '...ORRRRRRRRO.OO',
    '..ORRRDRRRRRROSO',
    '..ORRRDRRRRRSSSO',
    '..ORRRDRRRRRRO.O',
    '..ORRRDRRRRRRO.O',
    '..ORRRDRRRRRRO.O',
    '...ORRDRRRRRO..O',
    '...ORRRRRRRRRO.O',
    '...OOOOOOOOOOO..',
  ]],
  golem: [[
    '................',
    '....OOOOOOO.....',
    '...OSSSSSSSO....',
    '..OSSMSSSSSSO...',
    '..OSEESSSEESO...',
    '..OSSSSSSSSSO...',
    '.OOSSDDDDDSSOO..',
    'OSSOSSSSSSSOSSO.',
    'OSSOSSMSSSSOSSO.',
    'OSSOSSSSSMSOSSO.',
    'OMSOSSSSSSSOSMO.',
    'OOOOSSSDSSSOOOO.',
    '...OSSSDSSSO....',
    '...OSSOOOSSO....',
    '..OSSSO.OSSSO...',
    '..OOOOO.OOOOO...',
  ], [
    '................',
    '....OOOOOOO.....',
    '...OSSSSSSSO....',
    '..OSSMSSSSSSO...',
    '..OSEESSSEESO...',
    '..OSSSSSSSSSO...',
    '.OOSSDDDDDSSOO..',
    'OSSOSSSSSSSOSSO.',
    'OSSOSSMSSSSOSSO.',
    'OSSOSSSSSMSOSSO.',
    'OMSOSSSSSSSOSMO.',
    'OOOOSSSDSSSOOOO.',
    '...OSSSDSSSO....',
    '..OSSOO.OOSSO...',
    '.OSSSO...OSSSO..',
    '.OOOOO...OOOOO..',
  ]],
  boss: [[
    '........Y.Y.Y.Y.........',
    '........YYYYYYY.........',
    '.......OOOOOOOOO........',
    '......OKKKKKKKKKO.......',
    '......OKPPPPPPPKO.......',
    '......OKPEPPPEPKO.......',
    '......OKPPPPPPPKO.......',
    '......OKPPWPWPPKO.......',
    '.....OOOKPPPPPKOOO......',
    '...OOCCOOKKKKKOOCCOO....',
    '..OCCCCCOOOOOOOCCCCCO...',
    '.OCCCCRCKKYKKKKCRCCCCO..',
    '.OCCCCRCKKYKKKKCRCCCCO..',
    'OCCCCCRCKKKKKKKCRCCCCCO.',
    'OCCCCRRCKKYKKKKCRRCCCCO.',
    'OCCCCRCCKKKKKKKCCRCCCCO.',
    'OCCCRRCOKKKKKKKOCRRCCCO.',
    'OCCCRCCOKKKKKKKOCCRCCCO.',
    'OCCRRCCOKKOOOKKOCCRRCCO.',
    'OCCRCCCOKKO.OKKOCCCRCCO.',
    'OCRRCCO.OKO.OKO.OCCRRCO.',
    'OCRCCO..OKO.OKO..OCCRCO.',
    'OOOOO...OOO.OOO...OOOOO.',
  ], [
    '........Y.Y.Y.Y.........',
    '........YYYYYYY.........',
    '.......OOOOOOOOO........',
    '......OKKKKKKKKKO.......',
    '......OKPPPPPPPKO.......',
    '......OKPEPPPEPKO.......',
    '......OKPPPPPPPKO.......',
    '......OKPPWPWPPKO.......',
    '.....OOOKPPPPPKOOO......',
    '..OOCCCOOKKKKKOOCCCOO...',
    '.OCCCCCCOOOOOOOCCCCCCO..',
    'OCCCCCRCKKYKKKKCRCCCCCO.',
    'OCCCCCRCKKYKKKKCRCCCCCO.',
    'OCCCCCRCKKKKKKKCRCCCCCCO',
    'OCCCCRRCKKYKKKKCRRCCCCCO',
    'OCCCCRCCKKKKKKKCCRCCCCCO',
    'OCCCRRCOKKKKKKKOCRRCCCCO',
    'OCCCRCCOKKKKKKKOCCRCCCCO',
    'OCCRRCCOKKOOOKKOCCRRCCCO',
    'OCCRCCCOKO...OKOCCCRCCCO',
    'OCRRCCO.OKO.OKO.OCCRRCCO',
    'OCRCCO.OKO...OKO.OCCRCCO',
    'OOOOO..OOO...OOO..OOOOOO',
  ]],
};

const ENEMY_PAL = {
  bat: { P: '#5b2a6e', M: '#3a1847', R: '#ff3b3b' },
  ghoul: { G: '#7a9a5a', D: '#3e5230', T: '#5a4636', Y: '#e8e04a' },
  skeleton: { W: '#e8e2d0', G: '#a8a290', K: '#2a1f1f' },
  wraith: { L: '#cfe6ff', B: '#8fb4e0', K: '#28304a' },
  werewolf: { F: '#6b4a32', D: '#3f2a1c', E: '#ff3030', W: '#f0e8d8' },
  cultist: { R: '#7a1424', D: '#4a0a14', K: '#1a0a10', Y: '#ffcc33', S: '#8a6a3a' },
  golem: { S: '#7d7f8a', D: '#4f5160', M: '#4f7a3a', E: '#ff9a2a' },
  boss: { Y: '#ffd23f', K: '#1a1020', P: '#e8dcd8', E: '#ff2040', W: '#ffffff', C: '#7a0f22', R: '#c0283c' },
};
const ENEMY_SCALE = { bat: 3, ghoul: 3, skeleton: 3, wraith: 3, cultist: 3, werewolf: 4, golem: 4, boss: 6 };

// ---------------------------------------------------------------- pickups & world
const MISC = {
  gem: { rows: ['..OO..', '.OLMO.', 'OLLMMO', 'OLMMDO', 'OMMDDO', '.OMDO.', '..OO..'], scale: 2 },
  heart: { rows: ['.OO.OO.', 'ORROLRO', 'ORRRRRO', 'ORRRRRO', '.ORRRO.', '..ORO..', '...O...'], pal: { R: '#e0263c', L: '#ff9aa8' }, scale: 3 },
  coin: { rows: ['.OOOO.', 'OYYLYO', 'OYLYDO', 'OYYYDO', 'OYDDDO', '.OOOO.'], pal: { Y: '#ffd23f', L: '#fff6b0', D: '#b88a10' }, scale: 2 },
  bag: { rows: ['..OOOO..', '...OO...', '..OBBO..', '.OBBBBO.', 'OBBYYBBO', 'OBYBBYBO', 'OBBYYBBO', '.OOOOOO.'], pal: { B: '#8a5a2a', Y: '#ffd23f' }, scale: 3 },
  chest: {
    rows: [
      '..OOOOOOOO..',
      '.OWWWWWWWWO.',
      'OWWYWWWWYWWO',
      'OWWYWWWWYWWO',
      'OOOOOYYOOOOO',
      'OWWYWOOWYWWO',
      'OWWYWYYWYWWO',
      'OWWYWWWWYWWO',
      'OWWYWWWWYWWO',
      'OOOOOOOOOOOO',
    ], pal: { W: '#8a4a22', Y: '#ffd23f' }, scale: 3,
  },
  star: {
    rows: ['....O....', '...OYO...', '...OYO...', 'OOOOWOOOO', 'OYYWWWYYO', '.OOOWOOO.', '..OYOYO..', '.OYO.OYO.', '.OO...OO.'],
    pal: { Y: '#ffe680', W: '#ffffff' }, scale: 3,
  },
  brazier: {
    frames: [[
      '...YY...',
      '..YFFY..',
      '.YFWWFY.',
      '.YFWWFY.',
      '..FWWF..',
      'OOOOOOOO',
      'OGGGGGGO',
      '.OGDDGO.',
      '..OGGO..',
      '..OGGO..',
      '..OGGO..',
      '.OGGGGO.',
      'OOOOOOOO',
    ], [
      '....Y...',
      '..YYF...',
      '.YFFWY..',
      '.YFWWFY.',
      '..FWWF..',
      'OOOOOOOO',
      'OGGGGGGO',
      '.OGDDGO.',
      '..OGGO..',
      '..OGGO..',
      '..OGGO..',
      '.OGGGGO.',
      'OOOOOOOO',
    ]],
    pal: { Y: '#ffd23f', F: '#ff7b1c', W: '#fff3b0', G: '#5a5a66', D: '#33333d' }, scale: 3,
  },
  grave: { rows: ['...OOOO...', '..OSSSSO..', '.OSSLSSSO.', '.OSLLLSSO.', '.OSSLSSSO.', '.OSSLSSSO.', '.OSSSSSDO.', '.OSSSSSDO.', '.OSSSSDDO.', 'OOOOOOOOOO', 'OMMMMMMMMO', 'OOOOOOOOOO'], pal: { S: '#565a66', L: '#7a7f8c', D: '#3a3d46', M: '#2a2018' }, scale: 3 },
  cross: { rows: ['..OO..', '.OWWO.', 'OOWWOO', 'OWWWWO', 'OOWWOO', '.OWWO.', '.OWWO.', '.OWWO.', 'OOOOOO', 'OMMMMO', 'OOOOOO'], pal: { W: '#5d4a3a', M: '#2a2018' }, scale: 3 },
  bush: { rows: ['...O.O....', '..OGOGO.O.', '.OGDGGGOGO', 'OGGGDGGGGO', 'OGDGGGDGO.', '.OOGGGGOO.', '...OOOO...'], pal: { G: '#2f4a2c', D: '#1f3320' }, scale: 3 },
  bones: { rows: ['O......O', 'WO....OW', '.OWWWWO.', '.OWWWWO.', 'WO....OW', 'O......O'], pal: { W: '#cfc8b4' }, scale: 2 },
  flowers: { rows: ['.R...P.', 'RYR.PYP', '.R.G.P.', '..G.G..', '...G...'], pal: { R: '#a8324a', P: '#7a5ab0', Y: '#ffd23f', G: '#2f5a2c' }, scale: 3 },
  mushroom: { rows: ['.OOOO.', 'ORWRRO', 'ORRRWO', 'OOOOOO', '..OWO.', '..OWO.', '..OOO.'], pal: { R: '#8a2a3a', W: '#e8dcc0' }, scale: 3 },
  stump: { rows: ['.OOOOOO.', 'OLLWLLLO', 'OLWLLWLO', 'OBLLLLBO', 'OBBBBBBO', 'OBBOBBBO', 'OOOOOOOO'], pal: { L: '#a07850', W: '#7a5a3a', B: '#4a3020' }, scale: 3 },
};

const GEM_PAL = {
  blue: { L: '#bfe8ff', M: '#3f9bff', D: '#1d4fb0' },
  green: { L: '#c8ffc0', M: '#3cd05a', D: '#1a7a30' },
  red: { L: '#ffc0c8', M: '#ff3050', D: '#9a0f25' },
};

// ---------------------------------------------------------------- icons (12x12, drawn at 4x)
const ICON_ART = {
  hexbolt: { rows: ['....OOOO....', '..OOPPPPOO..', '.OPPLLPPPPO.', '.OPLWWLPPPO.', 'OPPLWWLPPPPO', 'OPPPLLPPPDPO', 'OPPPPPPPPDPO', 'OPPPPPPPDDPO', '.OPPPPPDDPO.', '.OPDDDDDDPO.', '..OODDDDOO..', '....OOOO....'], pal: { P: '#9b4dff', L: '#c9a0ff', W: '#ffffff', D: '#5a1fa8' } },
  scythe: { rows: ['..OOOOOO....', '.OSSSSSSOO..', 'OSLLOOOOSSO.', 'OSO.....OSO.', 'OO......OWO.', '........OWO.', '.......OWO..', '.......OWO..', '......OWO...', '......OWO...', '.....OWO....', '.....OO.....'], pal: { S: '#c0c8d8', L: '#ffffff', W: '#7a4a2a' } },
  daggers: { rows: ['..........OO', '.........OLO', '........OLSO', '.......OLSO.', '......OLSO..', '.....OLSO...', '..O.OLSO....', '..OOLSO.....', '...OGO......', '..OGOOO.....', '.OBO..O.....', '.OO.........'], pal: { L: '#ffffff', S: '#9aa4b8', G: '#ffd23f', B: '#7a4a2a' } },
  candles: { rows: ['.....OO.....', '....OYYO....', '....OYFO....', '.....OO.....', '.....OK.....', '....OWWO....', '....OWWO....', '....OWCO....', '....OWWO....', '..OOOWWOOO..', '..OGGGGGGO..', '...OOOOOO...'], pal: { Y: '#ffd23f', F: '#ff7b1c', K: '#222222', W: '#f3ead2', C: '#d8ccb0', G: '#c9962a' } },
  thorns: { rows: ['...O....O...', '..OGO..OGO..', '.OOGGOOGGOO.', 'OGGDOOOODGGO', '.OGO....OGO.', '.ODO....ODO.', '.ODO....ODO.', '.OGO....OGO.', 'OGGDOOOODGGO', '.OOGGOOGGOO.', '..OGO..OGO..', '...O....O...'], pal: { G: '#4caf50', D: '#2e6b30' } },
  axe: { rows: ['..OOO.......', '.OSSSO......', 'OSSLSSO.....', 'OSLLOSWO....', 'OSSOOWWO....', '.OOOWWO.....', '...OWWO.....', '....OWWO....', '.....OWWO...', '......OWWO..', '.......OWO..', '........O...'], pal: { S: '#e8dcc0', L: '#ffffff', W: '#8a5a33' } },
  bell: { rows: ['.....OO.....', '....OGGO....', '...OGYYGO...', '..OGYYYYGO..', '..OGYYYYGO..', '..OGYYYYGO..', '.OGYYYYYYGO.', '.OGGGGGGGGO.', '..OOOOOOOO..', '.....OBO..L.', '......O..LL.', '.........L..'], pal: { G: '#b07d1a', Y: '#ffd23f', B: '#6b4a1a', L: '#7fe7ff' } },
  flask: { rows: ['....OOOO....', '....OCCO....', '.....OO.....', '.....OO.....', '....OLLO....', '...OLLLLO...', '..OLBBBBLO..', '.OLBBWBBBLO.', '.OBBBBBBBBO.', '.OBBBBBBDBO.', '..OBBBBDBO..', '...OOOOOO...'], pal: { C: '#a0703a', L: '#cfe8ff', B: '#3fa0ff', W: '#ffffff', D: '#1d5fb0' } },

  hexstorm: { from: 'hexbolt', pal: { P: '#ff3366', L: '#ffa0b4', W: '#ffffff', D: '#9a0f35' } },
  reaper: { from: 'scythe', pal: { S: '#ff4058', L: '#ffc0c8', W: '#2a1a1a' } },
  quicksilver: { from: 'daggers', pal: { L: '#e0fbff', S: '#6fe3ff', G: '#ff5ad0', B: '#3a2a6a' } },
  vigil: { from: 'candles', pal: { Y: '#aaffff', F: '#44ccff', K: '#222222', W: '#ffeefa', C: '#d0c0e8', G: '#8a6ae0' } },
  bramble: { from: 'thorns', pal: { G: '#b05ae8', D: '#5c1f8a' } },
  cleaver: { from: 'axe', pal: { S: '#ffd23f', L: '#fff6b0', W: '#5a2a10' } },
  choir: { from: 'bell', pal: { G: '#3a6fb0', Y: '#8fd4ff', B: '#203a6a', L: '#ffffff' } },
  font: { from: 'flask', pal: { C: '#5a3a8a', L: '#e0c8ff', B: '#7a2cff', W: '#ffffff', D: '#3a0f8a' } },

  whetstone: { rows: ['............', '.......OO...', '......OWLO..', '.....OWLO...', '....OWLO....', '...OWLO.....', '..OOOOOOOOO.', '.OSSSSSSSSSO', '.OSLSSSSSSDO', '.OSSSSSSSDDO', '..OOOOOOOOO.', '............'], pal: { W: '#ffffff', L: '#c0c8d8', S: '#7f8896', D: '#4d5560' } },
  grimoire: { rows: ['............', '.OOOOOOOOOO.', '.ORRRRRRRRO.', '.ORGGGGGGRO.', '.ORGRRRRGRO.', '.ORGRYYRGRO.', '.ORGRYYRGRO.', '.ORGRRRRGRO.', '.ORGGGGGGRO.', '.ORRRRRRRRO.', '.OWWWWWWWWO.', '.OOOOOOOOOO.'], pal: { R: '#3b4fb0', G: '#d4af37', Y: '#ffd23f', W: '#eeeeee' } },
  chalice: { rows: ['............', 'OOOOOOOOOOOO', 'OGRRRRRRRRGO', 'OGRRLRRRRRGO', '.OGRRRRRRGO.', '..OGGGGGGO..', '....OGGO....', '.....OO.....', '....OGGO....', '....OGGO....', '..OGGGGGGO..', '..OOOOOOOO..'], pal: { R: '#b3122e', L: '#ff6b81', G: '#d4af37' } },
  boots: { rows: ['............', '..OOOO......', '..OBBO......', '..OBBO......', '..OBBO..O...', '..OBBO.OWO..', '..OBBOOWWO..', '..OBBBBBBO..', '..OBBBBBBBO.', '..ODDDDDDDO.', '..OOOOOOOOO.', '............'], pal: { B: '#8b5a2b', D: '#4a2c12', W: '#e0f0ff' } },
  hourglass: { rows: ['.OOOOOOOOOO.', '.OWWWWWWWWO.', '..OLLLLLLO..', '..OLYYYYLO..', '...OLYYLO...', '....OLLO....', '....OLLO....', '...OLLYLO...', '..OLLYYLLO..', '..OLYYYYLO..', '.OWWWWWWWWO.', '.OOOOOOOOOO.'], pal: { W: '#7a4a2a', L: '#cfe8ff', Y: '#f0c060' } },
  ironheart: { rows: ['............', '.OOO....OOO.', 'OSSSO..OSSSO', 'OSLSSOOSSSSO', 'OSLSSSSSSSSO', 'OSSSSSSSSSDO', '.OSSSSSSSDO.', '..OSSSSSDO..', '...OSSSDO...', '....OSDO....', '.....OO.....', '............'], pal: { S: '#9aa4b0', L: '#ffffff', D: '#5a6470' } },
  ring: { rows: ['....OOOO....', '...OBBBBO...', '....OBBO....', '...OOOOOO...', '..OGGGGGGO..', '.OGGOOOOGGO.', '.OGO....OGO.', '.OGO....OGO.', '.OGGOOOOGDO.', '..OGGGGGDO..', '...OOOOOO...', '............'], pal: { B: '#3fd0ff', G: '#ffd23f', D: '#a07820' } },
  coin: { rows: ['...OOOOOO...', '..OYYYYYYO..', '.OYLYYYYYDO.', 'OYLYYGGYYYDO', 'OYYYGGGGYYDO', 'OYYGGGGGGYDO', 'OYYYGGGGYYDO', 'OYYYYGYYYYDO', 'OYYYYGYYYDDO', '.ODYYYYYDDO.', '..ODDDDDDO..', '...OOOOOO...'], pal: { Y: '#ffd23f', L: '#fff6b0', D: '#b88a10', G: '#3cb043' } },
  mirror: { rows: ['...OOOOOO...', '..OGGGGGGO..', '.OGLLLLCCGO.', '.OGLWLLCCGO.', '.OGLLWLCCGO.', '.OGLLLLCCGO.', '.OGCLLLLCGO.', '..OGGGGGGO..', '....OGGO....', '....OGGO....', '...OGGGGO...', '...OOOOOO...'], pal: { G: '#d4af37', L: '#bfe6ff', C: '#8ac4f0', W: '#ffffff' } },
  feather: { rows: ['..........O.', '.........OWO', '........OWLO', '.......OWWLO', '......OWWLO.', '.....OWWLLO.', '....OWWLLO..', '...OWWLLO...', '..OWLLLO....', '..OOLLO.....', '.O.OOO......', 'O...........'], pal: { W: '#ffffff', L: '#a8d8ff' } },
  lodestone: { rows: ['............', '.OOOO..OOOO.', '.OWWO..OWWO.', '.ORRO..ORRO.', '.ORRO..ORRO.', '.ORRO..ORRO.', '.ORROOOORRO.', '.ORRRRRRRRO.', '..ORRRRRRO..', '...OOOOOO...', '............', '............'], pal: { R: '#d9283a', W: '#e6e6e6' } },
  shroud: { rows: ['............', '..OOOOOOOO..', '.OSSSSSSSSO.', '.OSLSSSSSSO.', '.OSLSSRSSSO.', '.OSSSRRRSSO.', '.OSSSSRSSDO.', '..OSSSSSDO..', '..OSSSSSDO..', '...OSSSDO...', '....OSDO....', '.....OO.....'], pal: { S: '#6d7c99', L: '#b9c6de', R: '#c22e3a', D: '#3d4760' } },
  eye: { rows: ['............', '............', '....OOOO....', '..OOWWWWOO..', '.OWWWBBWWWO.', 'OWWWBKKBWWWO', 'OWWWBKKBWWWO', '.OWWWBBWWWO.', '..OOWWWWOO..', '....OOOO....', '............', '............'], pal: { W: '#f4f0e8', B: '#2fb36a', K: '#000000' } },
  dice: { rows: ['............', '.OOOOOOOOOO.', '.OWWWWWWWWO.', '.OWKWWWWKWO.', '.OWWWWWWWWO.', '.OWWWKKWWWO.', '.OWWWKKWWWO.', '.OWWWWWWWWO.', '.OWKWWWWKWO.', '.OWWWWWWWDO.', '.ODDDDDDDDO.', '.OOOOOOOOOO.'], pal: { W: '#f4f0e8', K: '#b3122e', D: '#a89a90' } },
  goldbag: { rows: ['....OOOO....', '.....OO.....', '....OBBO....', '...OBBBBO...', '..OBBBBBBO..', '.OBBYYYYBBO.', '.OBYBBBBBBO.', '.OBBYYYYBBO.', '.OBBBBBBYBO.', '.OBBYYYYBBO.', '..OBBBBBBO..', '...OOOOOO...'], pal: { B: '#8a5a2a', Y: '#ffd23f' } },
  heartup: { rows: ['............', '.OOO...OOO..', 'ORRRO.ORRRO.', 'ORLRRORRRRO.', 'ORLRRRRRRRO.', 'ORRRRRRRRRO.', '.ORRRRRRRO..', '..ORRRRRO...', '...ORRRO....', '....ORO.....', '.....O......', '............'], pal: { R: '#e0263c', L: '#ff9aa8' } },
  revival: { rows: ['.....OO.....', '....OWWO....', '....OWWO....', '.OOOOWWOOOO.', '.OWWWWWWWWO.', '.OOOOWWOOOO.', '....OWWO....', '....OWWO....', '....OWWO....', '....OWWO....', '....OWWO....', '....OOOO....'], pal: { W: '#ffe680' } },
};

function makeIcon(id) {
  const d = ICON_ART[id];
  const base = d.from ? ICON_ART[d.from] : d;
  const c = rasterize(base.rows, d.pal, 4);
  ICON[id] = c;
  ICON_URL[id] = c.toDataURL();
}

function buildAllSprites() {
  for (const ch of CHARACTERS) defSprite('hero_' + ch.id, heroFrames(), ch.pal, PX, 8);
  for (const k in ART) defSprite(k, ART[k], ENEMY_PAL[k], ENEMY_SCALE[k], k === 'bat' ? 8 : 5);
  for (const col in GEM_PAL) defSprite('gem_' + col, [MISC.gem.rows], GEM_PAL[col], MISC.gem.scale);
  defSprite('gem_big', [MISC.gem.rows], GEM_PAL.red, 4);
  for (const k of ['heart', 'coin', 'bag', 'chest', 'star', 'grave', 'cross', 'bush', 'bones', 'flowers', 'mushroom', 'stump']) {
    defSprite(k, [MISC[k].rows], MISC[k].pal, MISC[k].scale);
  }
  defSprite('brazier', MISC.brazier.frames, MISC.brazier.pal, MISC.brazier.scale, 7);
  defSprite('magnet', [ICON_ART.lodestone.rows], ICON_ART.lodestone.pal, 2);
  for (const id in ICON_ART) makeIcon(id);
  // flying weapon sprites
  defSprite('axe_proj', [ICON_ART.axe.rows], ICON_ART.axe.pal, 3);
  defSprite('cleaver_proj', [ICON_ART.axe.rows], ICON_ART.cleaver.pal, 4);
  defSprite('flask_proj', [ICON_ART.flask.rows], ICON_ART.flask.pal, 2);
  defSprite('font_proj', [ICON_ART.flask.rows], ICON_ART.font.pal, 2);
}

// Portrait for menus: a hero frame as a data URL.
function heroPortrait(id, scale = 5) {
  const ch = CHARACTERS.find((c) => c.id === id);
  return rasterize(heroFrames()[0], ch.pal, scale).toDataURL();
}
