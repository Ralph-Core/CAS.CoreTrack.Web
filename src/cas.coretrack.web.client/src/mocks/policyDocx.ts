/**
 * Dev-only: builds a small, real .docx in the browser so the Policies mock can serve stamped copies to docx-preview
 * (the server stamps with OpenXML, ruling R7; this only imitates the result). A store-only ZIP writer (no
 * compression) keeps it free of any dependency. Also carries two hyperlinks, one `javascript:`, so the viewer's
 * link neutralising can be seen working.
 */

const CRC_TABLE = (() => {
  const table = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    table[n] = c >>> 0;
  }
  return table;
})();

function crc32(bytes: Uint8Array): number {
  let crc = 0xffffffff;
  for (const byte of bytes) crc = CRC_TABLE[(crc ^ byte) & 0xff] ^ (crc >>> 8);
  return (crc ^ 0xffffffff) >>> 0;
}

/** A store-only ZIP of `files` (name → bytes). */
function zip(files: [string, Uint8Array][]): Uint8Array<ArrayBuffer> {
  const encoder = new TextEncoder();
  const chunks: Uint8Array[] = [];
  const central: Uint8Array[] = [];
  let offset = 0;
  for (const [name, data] of files) {
    const nameBytes = encoder.encode(name);
    const crc = crc32(data);
    const local = new DataView(new ArrayBuffer(30));
    local.setUint32(0, 0x04034b50, true);
    local.setUint16(4, 20, true);
    local.setUint16(12, 33, true); // 1980-01-01
    local.setUint32(14, crc, true);
    local.setUint32(18, data.length, true);
    local.setUint32(22, data.length, true);
    local.setUint16(26, nameBytes.length, true);
    chunks.push(new Uint8Array(local.buffer), nameBytes, data);
    const entry = new DataView(new ArrayBuffer(46));
    entry.setUint32(0, 0x02014b50, true);
    entry.setUint16(4, 20, true);
    entry.setUint16(6, 20, true);
    entry.setUint16(14, 33, true);
    entry.setUint32(16, crc, true);
    entry.setUint32(20, data.length, true);
    entry.setUint32(24, data.length, true);
    entry.setUint16(28, nameBytes.length, true);
    entry.setUint32(42, offset, true);
    central.push(new Uint8Array(entry.buffer), nameBytes);
    offset += 30 + nameBytes.length + data.length;
  }
  const centralSize = central.reduce((sum, part) => sum + part.length, 0);
  const end = new DataView(new ArrayBuffer(22));
  end.setUint32(0, 0x06054b50, true);
  end.setUint16(8, files.length, true);
  end.setUint16(10, files.length, true);
  end.setUint32(12, centralSize, true);
  end.setUint32(16, offset, true);
  const parts = [...chunks, ...central, new Uint8Array(end.buffer)];
  const out = new Uint8Array(parts.reduce((sum, part) => sum + part.length, 0));
  let at = 0;
  for (const part of parts) {
    out.set(part, at);
    at += part.length;
  }
  return out;
}

const escapeXml = (text: string) => text.replace(/[<>&"']/g, (c) => `&#${c.charCodeAt(0)};`);

function pngBytes(dataUrl: string): Uint8Array | null {
  const match = /^data:image\/png;base64,([A-Za-z0-9+/=]+)$/.exec(dataUrl);
  if (!match) return null;
  const binary = atob(match[1]);
  return Uint8Array.from(binary, (c) => c.charCodeAt(0));
}

/** One stamped slot: the signature image and "First Last / date", as the server's stamp writes it. */
export interface MockStamp {
  signature: string;
  caption: string;
}

const W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
const para = (text: string, bold = false, size = 22) =>
  `<w:p><w:r><w:rPr>${bold ? "<w:b/>" : ""}<w:sz w:val="${size}"/></w:rPr><w:t xml:space="preserve">${escapeXml(text)}</w:t></w:r></w:p>`;

function picture(rel: string, id: number) {
  return `<w:r><w:drawing><wp:inline distT="0" distB="0" distL="0" distR="0"><wp:extent cx="1428750" cy="476250"/>`
    + `<wp:docPr id="${id}" name="Signature ${id}"/><a:graphic xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main">`
    + `<a:graphicData uri="http://schemas.openxmlformats.org/drawingml/2006/picture"><pic:pic xmlns:pic="http://schemas.openxmlformats.org/drawingml/2006/picture">`
    + `<pic:nvPicPr><pic:cNvPr id="${id}" name="signature${id}.png"/><pic:cNvPicPr/></pic:nvPicPr>`
    + `<pic:blipFill><a:blip r:embed="${rel}"/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>`
    + `<pic:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="1428750" cy="476250"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/></a:prstGeom></pic:spPr>`
    + `</pic:pic></a:graphicData></a:graphic></wp:inline></w:drawing></w:r>`;
}

/**
 * The document: title, body text, a table, two links, then the two signature slots ({EmployeeSignature} and the
 * management one), each stamped or blank.
 */
export function buildPolicyDocx(title: string, employee: MockStamp | null, management: MockStamp | null): Blob {
  const encoder = new TextEncoder();
  const media: [string, Uint8Array][] = [];
  const rels: string[] = [
    '<Relationship Id="rIdLink1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="https://onecoredevit.com/" TargetMode="External"/>',
    '<Relationship Id="rIdLink2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/hyperlink" Target="javascript:alert(document.domain)" TargetMode="External"/>',
  ];
  const slot = (label: string, stamp: MockStamp | null, index: number) => {
    const bytes = stamp ? pngBytes(stamp.signature) : null;
    if (!stamp || !bytes) return para(`${label}:`, true) + para(" ");
    const rel = `rIdSig${index}`;
    media.push([`word/media/signature${index}.png`, bytes]);
    rels.push(`<Relationship Id="${rel}" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="media/signature${index}.png"/>`);
    return para(`${label}:`, true) + `<w:p>${picture(rel, index)}<w:r><w:br/><w:t xml:space="preserve">${escapeXml(stamp.caption)}</w:t></w:r></w:p>`;
  };
  const cell = (text: string) => `<w:tc><w:tcPr><w:tcW w:w="4500" w:type="dxa"/></w:tcPr>${para(text)}</w:tc>`;
  const body = [
    para(title, true, 36),
    para("Effective December 1, 2026. This policy applies to every employee in the departments it is assigned to."),
    para("1. Purpose", true, 26),
    para("This document sets out what is expected of you and how the company protects its people, customers and data."),
    para("2. Summary of responsibilities", true, 26),
    `<w:tbl><w:tblPr><w:tblBorders><w:top w:val="single" w:sz="4"/><w:bottom w:val="single" w:sz="4"/><w:insideH w:val="single" w:sz="4"/></w:tblBorders></w:tblPr>`
      + `<w:tr>${cell("Area")}${cell("Expectation")}</w:tr><w:tr>${cell("Attendance")}${cell("Log in on time for every shift.")}</w:tr>`
      + `<w:tr>${cell("Customer data")}${cell("Never copy customer data outside approved tools.")}</w:tr></w:tbl>`,
    `<w:p><w:r><w:t xml:space="preserve">More: </w:t></w:r><w:hyperlink r:id="rIdLink1"><w:r><w:rPr><w:u w:val="single"/></w:rPr><w:t>company site</w:t></w:r></w:hyperlink>`
      + `<w:r><w:t xml:space="preserve"> · </w:t></w:r><w:hyperlink r:id="rIdLink2"><w:r><w:rPr><w:u w:val="single"/></w:rPr><w:t>scripted link (neutralised)</w:t></w:r></w:hyperlink></w:p>`,
    para("3. Acknowledgement", true, 26),
    slot("Employee Signature", employee, 1),
    slot("Management Signature", management, 2),
  ].join("");
  const document = `<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:document xmlns:w="${W}" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships" xmlns:wp="http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing"><w:body>${body}<w:sectPr><w:pgSz w:w="12240" w:h="15840"/><w:pgMar w:top="1080" w:right="1080" w:bottom="1080" w:left="1080"/></w:sectPr></w:body></w:document>`;
  const files: [string, Uint8Array][] = [
    ["[Content_Types].xml", encoder.encode('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Default Extension="png" ContentType="image/png"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>')],
    ["_rels/.rels", encoder.encode('<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>')],
    ["word/document.xml", encoder.encode(document)],
    ["word/_rels/document.xml.rels", encoder.encode(`<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">${rels.join("")}</Relationships>`)],
    ...media,
  ];
  return new Blob([zip(files)], { type: "application/vnd.openxmlformats-officedocument.wordprocessingml.document" });
}
