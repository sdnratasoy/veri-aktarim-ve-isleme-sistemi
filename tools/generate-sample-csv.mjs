#!/usr/bin/env node
// Örnek müşteri CSV dosyası üretici.
//
// Kullanım:
//   node tools/generate-sample-csv.mjs
//   node tools/generate-sample-csv.mjs --rows 1000000 --out samples/customers-1m.csv
//
// Seçenekler:
//   --rows        Toplam satır sayısı (varsayılan 10000)
//   --invalid     Bilerek hatalı üretilecek satır sayısı (varsayılan: toplamın %2.5'i)
//   --duplicates  Bilerek mükerrer üretilecek satır sayısı (varsayılan: toplamın %1.5'i)
//   --out         Çıktı dosyası (varsayılan samples/customers-10000.csv)
//   --seed        Tekrarlanabilir sonuç için tohum değeri (varsayılan 42)

import { mkdir, writeFile } from 'node:fs/promises';
import { dirname } from 'node:path';

const HEADER = 'Customer ID,First Name,Last Name,National ID,Email,Phone,Birth Date,Created Date';

const FIRST_NAMES = ['Ayşe', 'Mehmet', 'Elif', 'Ahmet', 'Zeynep', 'Mustafa', 'Merve', 'Ali', 'Büşra', 'Emre',
  'Şule', 'Burak', 'Gül', 'Oğuz', 'İpek', 'Can', 'Dilara', 'Yusuf', 'Nazlı', 'Kerem', 'Hatice', 'Okan', 'Derya', 'Serkan'];
const LAST_NAMES = ['Yılmaz', 'Kaya', 'Demir', 'Şahin', 'Çelik', 'Yıldız', 'Öztürk', 'Aydın', 'Özdemir', 'Arslan',
  'Doğan', 'Kılıç', 'Aslan', 'Çetin', 'Koç', 'Kurt', 'Özkan', 'Şen', 'Erdoğan', 'Güneş'];

const TR_TO_ASCII = { ç: 'c', ğ: 'g', ı: 'i', i̇: 'i', ö: 'o', ş: 's', ü: 'u', Ç: 'C', Ğ: 'G', İ: 'I', Ö: 'O', Ş: 'S', Ü: 'U' };

function parseArgs(argv) {
  const options = {};
  for (let i = 0; i < argv.length; i += 2) {
    options[argv[i].replace(/^--/, '')] = argv[i + 1];
  }
  return options;
}

function mulberry32(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function toAscii(value) {
  return value.replace(/[çğıiöşüÇĞİÖŞÜ]/g, (ch) => TR_TO_ASCII[ch] ?? ch).toLowerCase();
}

/** T.C. kimlik numarası: 9 haneli taban + 2 kontrol hanesi. */
function buildNationalId(base9) {
  const d = [...base9].map(Number);
  const oddSum = d[0] + d[2] + d[4] + d[6] + d[8];
  const evenSum = d[1] + d[3] + d[5] + d[7];
  const tenth = (((oddSum * 7 - evenSum) % 10) + 10) % 10;
  const eleventh = [...d, tenth].reduce((a, b) => a + b, 0) % 10;
  return `${base9}${tenth}${eleventh}`;
}

function formatDate(date, style) {
  const y = date.getUTCFullYear();
  const m = String(date.getUTCMonth() + 1).padStart(2, '0');
  const d = String(date.getUTCDate()).padStart(2, '0');
  return style === 'dotted' ? `${d}.${m}.${y}` : `${y}-${m}-${d}`;
}

async function main() {
  const args = parseArgs(process.argv.slice(2));
  const totalRows = Number(args.rows ?? 10000);
  const invalidCount = Number(args.invalid ?? Math.round(totalRows * 0.025));
  const duplicateCount = Number(args.duplicates ?? Math.round(totalRows * 0.015));
  const outFile = args.out ?? 'samples/customers-10000.csv';
  const seed = Number(args.seed ?? 42);

  if (invalidCount + duplicateCount >= totalRows) {
    throw new Error('--invalid ve --duplicates toplamı --rows değerinden küçük olmalıdır.');
  }

  const rng = mulberry32(seed);
  const pick = (items) => items[Math.floor(rng() * items.length)];
  const between = (min, max) => min + Math.floor(rng() * (max - min + 1));
  const randomDate = (fromIso, toIso) => {
    const from = Date.parse(fromIso);
    const to = Date.parse(toIso);
    return new Date(from + rng() * (to - from));
  };

  const usedNationalIds = new Set();
  const nextNationalId = () => {
    let nid;
    do {
      const base = String(between(100000000, 999999999));
      nid = buildNationalId(base);
    } while (usedNationalIds.has(nid));
    usedNationalIds.add(nid);
    return nid;
  };

  const validCount = totalRows - invalidCount - duplicateCount;
  const validRecords = [];

  for (let i = 1; i <= validCount; i++) {
    const first = pick(FIRST_NAMES);
    const last = pick(LAST_NAMES);
    validRecords.push({
      customerId: `CUST-${String(i).padStart(7, '0')}`,
      firstName: first,
      lastName: last,
      nationalId: nextNationalId(),
      email: `${toAscii(first)}.${toAscii(last)}${i}@example.com`,
      phone: `05${String(between(0, 999999999)).padStart(9, '0')}`,
      birthDate: formatDate(randomDate('1950-01-01', '2007-12-31'), rng() < 0.8 ? 'iso' : 'dotted'),
      createdDate: formatDate(randomDate('2010-01-01', '2026-12-17'), rng() < 0.8 ? 'iso' : 'dotted'),
    });
  }

  const toLine = (r) => [r.customerId, r.firstName, r.lastName, r.nationalId, r.email, r.phone, r.birthDate, r.createdDate].join(',');

  const lines = validRecords.map(toLine);

  // Mükerrer satırlar: mevcut bir T.C. kimlik numarasını farklı müşteri numarası/e-posta ile tekrar eder.
  for (let i = 0; i < duplicateCount; i++) {
    const source = pick(validRecords);
    lines.push(toLine({
      ...source,
      customerId: `CUST-DUP-${String(i + 1).padStart(6, '0')}`,
      email: `copy${i + 1}.${toAscii(source.firstName)}@example.com`,
    }));
  }

  // Hatalı satırlar: her biri farklı bir doğrulama kuralını ihlal eder.
  for (let i = 0; i < invalidCount; i++) {
    const source = pick(validRecords);
    const broken = { ...source, customerId: `CUST-BAD-${String(i + 1).padStart(6, '0')}` };
    switch (i % 8) {
      case 0: broken.nationalId = source.nationalId.slice(0, 10) + ((Number(source.nationalId[10]) + 1) % 10); break;
      case 1: broken.email = 'gecersiz-eposta.example.com'; break;
      case 2: broken.lastName = ''; break;
      case 3: broken.birthDate = '13-45-1990'; break;
      case 4: broken.createdDate = '2099-01-01'; break;
      case 5: broken.phone = '05321'; break;
      case 6: broken.nationalId = '0' + source.nationalId.slice(1); break;
      case 7: broken.customerId = 'CUST 000'; break;
    }
    const position = between(0, lines.length);
    lines.splice(position, 0, toLine(broken));
  }

  const content = [HEADER, ...lines].join('\n') + '\n';
  await mkdir(dirname(outFile), { recursive: true });
  await writeFile(outFile, content, 'utf8');

  console.log(`Oluşturuldu: ${outFile}`);
  console.log(`Toplam satır: ${lines.length}`);
  console.log(`Geçerli (beklenen): ${validCount}`);
  console.log(`Hatalı (beklenen): ${invalidCount}`);
  console.log(`Mükerrer (beklenen): ${duplicateCount}`);
}

main().catch((error) => {
  console.error(error.message);
  process.exit(1);
});
