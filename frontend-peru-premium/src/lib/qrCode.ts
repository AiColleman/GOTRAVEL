/**
 * Codificador QR estándar ISO/IEC 18004 (Modo Byte UTF-8, Nivel de Corrección L, Versiones 1–6).
 * Genera matrices QR 100 % reales y escaneables por cámaras nativas de iOS y Android sin dependencias externas.
 */

interface QrVersionSpec {
  version: number;
  totalCodewords: number;
  ecCodewordsPerBlock: number;
  numBlocks: number;
  alignmentCenters: number[];
}

// ISO/IEC 18004 Tabla 1 y Tabla 9 — Nivel de corrección L (ecFormatBits = 0b01)
const QR_VERSIONS_L: readonly QrVersionSpec[] = [
  { version: 1, totalCodewords: 26, ecCodewordsPerBlock: 7, numBlocks: 1, alignmentCenters: [] },
  { version: 2, totalCodewords: 44, ecCodewordsPerBlock: 10, numBlocks: 1, alignmentCenters: [6, 18] },
  { version: 3, totalCodewords: 70, ecCodewordsPerBlock: 15, numBlocks: 1, alignmentCenters: [6, 22] },
  { version: 4, totalCodewords: 100, ecCodewordsPerBlock: 20, numBlocks: 1, alignmentCenters: [6, 26] },
  { version: 5, totalCodewords: 134, ecCodewordsPerBlock: 26, numBlocks: 1, alignmentCenters: [6, 30] },
  { version: 6, totalCodewords: 172, ecCodewordsPerBlock: 18, numBlocks: 2, alignmentCenters: [6, 34] },
];

// Tablas de logaritmo y exponencial en GF(256) con polinomio primitivo x^8 + x^4 + x^3 + x^2 + 1 (0x11D)
const GF_EXP = new Uint8Array(512);
const GF_LOG = new Uint8Array(256);

(() => {
  let x = 1;
  for (let i = 0; i < 255; i++) {
    GF_EXP[i] = x;
    GF_LOG[x] = i;
    x <<= 1;
    if (x & 0x100) x ^= 0x11d;
  }
  for (let i = 255; i < 512; i++) {
    GF_EXP[i] = GF_EXP[i - 255]!;
  }
})();

export function gfMultiply(a: number, b: number): number {
  if (a === 0 || b === 0) return 0;
  return GF_EXP[GF_LOG[a]! + GF_LOG[b]!]!;
}

function buildReedSolomonDivisor(degree: number): Uint8Array {
  const result = new Uint8Array(degree);
  result[degree - 1] = 1;
  let root = 1;
  for (let i = 0; i < degree; i++) {
    for (let j = 0; j < degree; j++) {
      result[j] = gfMultiply(result[j]!, root);
      if (j + 1 < degree) {
        result[j] ^= result[j + 1]!;
      }
    }
    root = gfMultiply(root, 0x02);
  }
  return result;
}

export function computeReedSolomonRemainder(data: Uint8Array, ecDegree: number): Uint8Array {
  const divisor = buildReedSolomonDivisor(ecDegree);
  const remainder = new Uint8Array(ecDegree);
  for (let i = 0; i < data.length; i++) {
    const factor = data[i]! ^ remainder[0]!;
    remainder.copyWithin(0, 1);
    remainder[ecDegree - 1] = 0;
    for (let j = 0; j < ecDegree; j++) {
      remainder[j] ^= gfMultiply(divisor[j]!, factor);
    }
  }
  return remainder;
}

function appendBits(val: number, len: number, bits: number[]): void {
  for (let i = len - 1; i >= 0; i--) {
    bits.push((val >>> i) & 1);
  }
}

function computeFormatBits(ecFormatBits: number, mask: number): number {
  const data = (ecFormatBits << 3) | mask;
  let rem = data;
  for (let i = 0; i < 10; i++) {
    rem = (rem << 1) ^ ((rem >>> 9) * 0x537);
  }
  return ((data << 10) | rem) ^ 0x5412;
}

function maskCondition(mask: number, r: number, c: number): boolean {
  switch (mask) {
    case 0:
      return (r + c) % 2 === 0;
    case 1:
      return r % 2 === 0;
    case 2:
      return c % 3 === 0;
    case 3:
      return (r + c) % 3 === 0;
    case 4:
      return (Math.floor(r / 2) + Math.floor(c / 3)) % 2 === 0;
    case 5:
      return ((r * c) % 2) + ((r * c) % 3) === 0;
    case 6:
      return (((r * c) % 2) + ((r * c) % 3)) % 2 === 0;
    default:
      return (((r + c) % 2) + ((r * c) % 3)) % 2 === 0;
  }
}

function computePenaltyScore(modules: boolean[][]): number {
  const size = modules.length;
  let score = 0;

  // Regla 1: 5 o más módulos consecutivos del mismo color en filas y columnas
  for (let r = 0; r < size; r++) {
    let runColor = modules[r]![0]!;
    let runLen = 1;
    for (let c = 1; c < size; c++) {
      if (modules[r]![c] === runColor) {
        runLen++;
        if (runLen === 5) score += 3;
        else if (runLen > 5) score += 1;
      } else {
        runColor = modules[r]![c]!;
        runLen = 1;
      }
    }
  }

  for (let c = 0; c < size; c++) {
    let runColor = modules[0]![c]!;
    let runLen = 1;
    for (let r = 1; r < size; r++) {
      if (modules[r]![c] === runColor) {
        runLen++;
        if (runLen === 5) score += 3;
        else if (runLen > 5) score += 1;
      } else {
        runColor = modules[r]![c]!;
        runLen = 1;
      }
    }
  }

  // Regla 2: bloques homogéneos 2x2
  for (let r = 0; r < size - 1; r++) {
    for (let c = 0; c < size - 1; c++) {
      const color = modules[r]![c]!;
      if (
        modules[r]![c + 1] === color &&
        modules[r + 1]![c] === color &&
        modules[r + 1]![c + 1] === color
      ) {
        score += 3;
      }
    }
  }

  // Regla 4: proporción de módulos oscuros respecto al 50 %
  let dark = 0;
  for (let r = 0; r < size; r++) {
    for (let c = 0; c < size; c++) {
      if (modules[r]![c]) dark++;
    }
  }
  const total = size * size;
  const k = Math.ceil((Math.abs(dark * 20 - total * 10) + total - 1) / total) - 1;
  score += Math.max(0, k) * 10;

  return score;
}

function drawFormatBits(
  modules: boolean[][],
  isFunction: boolean[][],
  ecFormatBits: number,
  mask: number
): void {
  const size = modules.length;
  const bits = computeFormatBits(ecFormatBits, mask);
  const getBit = (i: number) => ((bits >>> i) & 1) === 1;

  // Copia superior-izquierda: bits 0..5 en col 8 (filas 0..5), bit 6 en (7,8), bit 7 en (8,8), bit 8 en (8,7), bits 9..14 en fila 8 (cols 5..0)
  for (let i = 0; i <= 5; i++) {
    modules[i]![8] = getBit(i);
    isFunction[i]![8] = true;
  }
  modules[7]![8] = getBit(6);
  isFunction[7]![8] = true;
  modules[8]![8] = getBit(7);
  isFunction[8]![8] = true;
  modules[8]![7] = getBit(8);
  isFunction[8]![7] = true;
  for (let i = 9; i < 15; i++) {
    modules[8]![14 - i] = getBit(i);
    isFunction[8]![14 - i] = true;
  }

  // Segunda copia dividida: derecha (bits 0..7 en fila 8, cols size-1 .. size-8) y abajo (bits 8..14 en col 8, filas size-7 .. size-1)
  for (let i = 0; i < 8; i++) {
    modules[8]![size - 1 - i] = getBit(i);
    isFunction[8]![size - 1 - i] = true;
  }
  for (let i = 8; i < 15; i++) {
    modules[size - 15 + i]![8] = getBit(i);
    isFunction[size - 15 + i]![8] = true;
  }

  // Módulo oscuro fijo ISO/IEC 18004
  modules[size - 8]![8] = true;
  isFunction[size - 8]![8] = true;
}

export interface EncodedQrMatrix {
  version: number;
  size: number;
  modules: boolean[][];
  codewords: Uint8Array;
}

export function encodeIsoQrCode(text: string): EncodedQrMatrix {
  const payload = new TextEncoder().encode(text);

  // Elegir la versión más compacta cuya capacidad en modo Byte cubra payload.length
  const spec = QR_VERSIONS_L.find((s) => {
    const dataCodewords = s.totalCodewords - s.ecCodewordsPerBlock * s.numBlocks;
    const maxBytes = dataCodewords - 2; // 4 bits modo (0100) + 8 bits longitud + 4 bits terminador = 2 bytes
    return payload.length <= maxBytes;
  });

  if (!spec) {
    throw new Error(`El contenido QR excede la capacidad máxima soportada (${payload.length} bytes).`);
  }

  const dataCodewordsCount = spec.totalCodewords - spec.ecCodewordsPerBlock * spec.numBlocks;
  const dataBitsCapacity = dataCodewordsCount * 8;
  const bits: number[] = [];

  // Indicador de modo Byte (0100) + longitud de 8 bits (Versiones 1–9) + bytes UTF-8
  appendBits(0b0100, 4, bits);
  appendBits(payload.length, 8, bits);
  for (const byte of payload) {
    appendBits(byte, 8, bits);
  }

  // Terminador de hasta 4 ceros + relleno a múltiplo de 8 + bytes de relleno 0xEC / 0x11
  appendBits(0, Math.min(4, dataBitsCapacity - bits.length), bits);
  appendBits(0, (8 - (bits.length % 8)) % 8, bits);

  for (let padIdx = 0; bits.length < dataBitsCapacity; padIdx++) {
    appendBits(padIdx % 2 === 0 ? 0xec : 0x11, 8, bits);
  }

  const dataCodewords = new Uint8Array(dataCodewordsCount);
  for (let i = 0; i < bits.length; i++) {
    dataCodewords[i >>> 3]! |= bits[i]! << (7 - (i & 7));
  }

  // División en bloques Reed-Solomon e intercalado estándar
  const blockDataLen = Math.floor(dataCodewordsCount / spec.numBlocks);
  const dataBlocks: Uint8Array[] = [];
  const ecBlocks: Uint8Array[] = [];
  for (let b = 0; b < spec.numBlocks; b++) {
    const slice = dataCodewords.subarray(b * blockDataLen, (b + 1) * blockDataLen);
    dataBlocks.push(slice);
    ecBlocks.push(computeReedSolomonRemainder(slice, spec.ecCodewordsPerBlock));
  }

  const allCodewords = new Uint8Array(spec.totalCodewords);
  let cursor = 0;
  for (let i = 0; i < blockDataLen; i++) {
    for (let b = 0; b < spec.numBlocks; b++) {
      allCodewords[cursor++] = dataBlocks[b]![i]!;
    }
  }
  for (let i = 0; i < spec.ecCodewordsPerBlock; i++) {
    for (let b = 0; b < spec.numBlocks; b++) {
      allCodewords[cursor++] = ecBlocks[b]![i]!;
    }
  }

  // Construcción de la matriz base y patrones funcionales
  const size = spec.version * 4 + 17;
  const baseModules: boolean[][] = Array.from({ length: size }, () => Array(size).fill(false));
  const isFunction: boolean[][] = Array.from({ length: size }, () => Array(size).fill(false));

  const setFunctionModule = (r: number, c: number, dark: boolean) => {
    if (r < 0 || r >= size || c < 0 || c >= size) return;
    baseModules[r]![c] = dark;
    isFunction[r]![c] = true;
  };

  // Patrones de búsqueda (7x7) + separadores blancos (8x8)
  const drawFinder = (topR: number, leftC: number) => {
    for (let dr = -1; dr <= 7; dr++) {
      for (let dc = -1; dc <= 7; dc++) {
        const r = topR + dr;
        const c = leftC + dc;
        const inOuter = dr >= 0 && dr <= 6 && dc >= 0 && dc <= 6;
        const isRing = dr === 0 || dr === 6 || dc === 0 || dc === 6;
        const isCenter = dr >= 2 && dr <= 4 && dc >= 2 && dc <= 4;
        setFunctionModule(r, c, inOuter && (isRing || isCenter));
      }
    }
  };

  drawFinder(0, 0);
  drawFinder(0, size - 7);
  drawFinder(size - 7, 0);

  // Patrones de sincronización (fila 6 y columna 6)
  for (let i = 8; i < size - 8; i++) {
    setFunctionModule(6, i, i % 2 === 0);
    setFunctionModule(i, 6, i % 2 === 0);
  }

  // Patrones de alineamiento (5x5) excluyendo esquinas de búsqueda
  const centers = spec.alignmentCenters;
  for (let i = 0; i < centers.length; i++) {
    for (let j = 0; j < centers.length; j++) {
      if (
        (i === 0 && j === 0) ||
        (i === 0 && j === centers.length - 1) ||
        (i === centers.length - 1 && j === 0)
      ) {
        continue;
      }
      const cr = centers[i]!;
      const cc = centers[j]!;
      for (let dr = -2; dr <= 2; dr++) {
        for (let dc = -2; dc <= 2; dc++) {
          const dist = Math.max(Math.abs(dr), Math.abs(dc));
          setFunctionModule(cr + dr, cc + dc, dist !== 1);
        }
      }
    }
  }

  // Reservar posiciones de formato antes de colocar los codewords
  drawFormatBits(baseModules, isFunction, 0b01, 0);

  // Colocación en zigzag de 2 columnas desde (size-1, size-1)
  let bitIdx = 0;
  const totalBits = allCodewords.length * 8;
  for (let right = size - 1; right >= 1; right -= 2) {
    if (right === 6) right = 5;
    const upward = ((right + 1) & 2) === 0;
    for (let vert = 0; vert < size; vert++) {
      const r = upward ? size - 1 - vert : vert;
      for (let j = 0; j < 2; j++) {
        const c = right - j;
        if (!isFunction[r]![c]) {
          let dark = false;
          if (bitIdx < totalBits) {
            dark = ((allCodewords[bitIdx >>> 3]! >>> (7 - (bitIdx & 7))) & 1) === 1;
            bitIdx++;
          }
          baseModules[r]![c] = dark;
        }
      }
    }
  }

  // Evaluar las 8 máscaras oficiales y elegir la de menor penalización ISO
  let bestMask = 0;
  let bestScore = Number.POSITIVE_INFINITY;
  let bestModules = baseModules;

  for (let mask = 0; mask < 8; mask++) {
    const candidate = baseModules.map((row) => [...row]);
    for (let r = 0; r < size; r++) {
      for (let c = 0; c < size; c++) {
        if (!isFunction[r]![c] && maskCondition(mask, r, c)) {
          candidate[r]![c] = !candidate[r]![c];
        }
      }
    }
    drawFormatBits(candidate, isFunction, 0b01, mask);
    const penalty = computePenaltyScore(candidate);
    if (penalty < bestScore) {
      bestScore = penalty;
      bestMask = mask;
      bestModules = candidate;
    }
  }

  drawFormatBits(bestModules, isFunction, 0b01, bestMask);

  return {
    version: spec.version,
    size,
    modules: bestModules,
    codewords: allCodewords,
  };
}
