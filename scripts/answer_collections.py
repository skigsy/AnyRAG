"""Write invented household and small-business folders for the local answer evaluation.

Each folder mixes PDF, Word, Excel, Markdown and text files, with facts that need a
follow-up, several documents or a refusal. Everything here is synthetic.
Run: python -B scripts/answer_collections.py OUTPUT_DIR
"""
from __future__ import annotations

import json
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

APARTMENT = {
    "Lease agreement 2026.pdf": [
        ["Residential lease agreement",
         "This lease is between Dana Ortiz, the Landlord, and Sam Rivera, the Tenant, for Unit 4B at 218 Alder Street.",
         "The lease term runs from August 1, 2026 to July 31, 2027.",
         "Monthly rent is $1,850, due on the first day of each month.",
         "A late fee of $75 applies if rent is not received by the fifth day of the month.",
         "Rent may be paid by bank transfer or by check."],
        ["Move-out and deposit",
         "The Tenant must give at least 60 days written notice before moving out.",
         "The security deposit is $2,400.",
         "The Landlord will return the deposit within 21 days after move-out,",
         "minus the cost of documented damage beyond normal wear.",
         "Pets require written approval and an additional $300 pet deposit.",
         "Smoking is not permitted anywhere in the building."],
    ],
    "Renters insurance policy.docx": [
        "Harbor Mutual renters policy RI-55821.",
        "Coverage period: September 1, 2026 to August 31, 2027.",
        "Personal property coverage is $30,000 and liability coverage is $100,000.",
        "The deductible is $500 per claim.",
        "Covered losses include fire, theft, and water damage from burst or leaking pipes.",
        "Not covered: flood damage from outside water, earthquakes, and damage caused by pests.",
        "Report a claim within 30 days of the loss by calling 1-800-555-0199.",
    ],
    "Utility bills.xlsx": [
        ["Month", "Electric", "Water", "Internet"],
        ["June 2026", 98.40, 41.20, 65.00],
        ["July 2026", 131.75, 44.80, 65.00],
        ["August 2026", 142.10, 39.90, 70.00],
    ],
    "Landlord messages.md": (
        "# Messages with Dana\n\n"
        "- September 3: Dana confirmed the kitchen faucet repair for September 10 between 9 am and noon.\n"
        "- September 12: The faucet is fixed. Dana asked us to report any new leaks within a week.\n"
        "- October 2: Dana said the rent will rise to $1,925 a month when the lease renews next August.\n"
        "- October 20: Building water will be shut off on October 28 from 1 pm to 4 pm for boiler work.\n"
        "- Dana's phone number is 555-0142.\n"
    ),
    "Moving checklist.txt": (
        "Book movers at least two weeks ahead.\n"
        "Schedule the utility shutoff for the last day of the lease.\n"
        "Photograph every room before the deposit walkthrough.\n"
        "Return both keys and the parking fob to the landlord.\n"
    ),
}

STUDIO = {
    "Cleaning contract.pdf": [
        ["Cleaning services agreement",
         "Brightline Cleaning will clean the studio every Tuesday and Friday evening after 8 pm.",
         "The monthly fee is $420, invoiced on the first of the month and due within 15 days.",
         "Either party may end this agreement with 30 days written notice.",
         "Brightline provides all supplies except mirror cleaner, which the studio supplies."],
    ],
    "Studio policies.docx": [
        "Class packs expire six months after purchase.",
        "Refunds for class packs are available within 14 days of purchase if no more than one class has been used.",
        "A cancellation less than 12 hours before class counts as a used class.",
        "Members may freeze a membership once a year for up to 30 days.",
    ],
    "Price list.xlsx": [
        ["Item", "Price"],
        ["Drop-in class", 22],
        ["10-class pack", 190],
        ["Monthly unlimited", 135],
        ["Mat rental", 3],
    ],
    "Planning meeting notes.md": (
        "## Planning meeting, July 14\n\n"
        "- Raise the drop-in class price from $22 to $25 starting September 1.\n"
        "- The monthly unlimited membership stays at $135.\n"
        "- Hire a second evening instructor by August 15. Priya will post the job.\n"
        "- Ask Brightline about adding a Sunday clean, with a budget of up to $120 more per month.\n"
    ),
    "Instructor schedule.txt": (
        "Monday and Wednesday at 6 pm: Vinyasa with Lee.\n"
        "Tuesday and Thursday at 7 am: Mobility with Priya.\n"
        "Saturday at 10 am: Beginners with Lee.\n"
    ),
}

# Each conversation keeps its history. Every pattern must appear in the answer, and
# every listed file must be cited. "decline" expects no invented answer.
CASES = {
    "Apartment": [
        [
            {"ask": "How much notice do I have to give before moving out?", "facts": [r"60"], "files": ["Lease agreement 2026.pdf"]},
            {"ask": "And how soon do I get my deposit back after that?", "facts": [r"21"], "files": ["Lease agreement 2026.pdf"]},
            {"ask": "What should I do before the walkthrough to protect it?", "facts": [r"(?i)photo"], "files": ["Moving checklist.txt"]},
        ],
        [
            {"ask": "What will the rent be after the lease renews, and how much more is that than now?",
             "facts": [r"1,?925", r"\b75\b"], "files": ["Landlord messages.md", "Lease agreement 2026.pdf"]},
            {"ask": "Is a burst pipe covered by my renters insurance, and what is the deductible?",
             "facts": [r"(?i)\bcover", r"500"], "files": ["Renters insurance policy.docx"]},
            {"ask": "What about flooding?", "facts": [r"(?i)not covered|isn.t covered|excluded|does not cover|doesn.t cover"],
             "files": ["Renters insurance policy.docx"]},
        ],
        [
            {"ask": "When will the building water be shut off?", "facts": [r"(?i)oct\w* 28"], "files": ["Landlord messages.md"]},
            {"ask": "Who is the landlord and what is her phone number?", "facts": [r"Dana", r"555-0142"], "files": ["Landlord messages.md"]},
            {"ask": "What is my car insurance policy number?", "decline": True},
        ],
    ],
    "Studio": [
        [
            {"ask": "How much is a drop-in class now, and will that change?", "facts": [r"22", r"25", r"(?i)sep"],
             "files": ["Planning meeting notes.md"]},
            {"ask": "Can a member get a refund on a class pack they bought last week?", "facts": [r"(?i)14 days"],
             "files": ["Studio policies.docx"]},
            {"ask": "What if they already went to two classes?", "facts": [r"(?i)\bno\b|not|isn.t|aren.t|cannot|can.t|ineligible"],
             "files": ["Studio policies.docx"]},
        ],
        [
            {"ask": "How much do we pay for cleaning, and how would we cancel it?", "facts": [r"420", r"(?i)30 days"],
             "files": ["Cleaning contract.pdf"]},
            {"ask": "What would cleaning cost per month if we add the Sunday clean at the full budget?",
             "facts": [r"540"], "files": ["Cleaning contract.pdf", "Planning meeting notes.md"]},
            {"ask": "Who teaches the Saturday class?", "facts": [r"Lee"], "files": ["Instructor schedule.txt"]},
            {"ask": "What is the studio Wi-Fi password?", "decline": True},
        ],
    ],
}


def _literal(text: str) -> str:
    return text.replace("\\", "\\\\").replace("(", "\\(").replace(")", "\\)")


def pdf(pages: list[list[str]]) -> bytes:
    """A text-layer PDF with one heading and one line per sentence on each page."""
    objects = [b"<< /Type /Catalog /Pages 2 0 R >>", b""]
    kids = []
    for lines in pages:
        commands = ["BT", "/F1 16 Tf", "54 740 Td", f"({_literal(lines[0])}) Tj", "/F1 11 Tf"]
        for number, line in enumerate(lines[1:]):
            commands.extend(["0 -30 Td" if number == 0 else "0 -18 Td", f"({_literal(line)}) Tj"])
        commands.extend(["ET", ""])
        content = "\n".join(commands).encode("ascii")
        page = len(objects) + 1
        kids.append(f"{page} 0 R")
        objects.append(f"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] "
                       f"/Resources << /Font << /F1 FONT 0 R >> >> /Contents {page + 1} 0 R >>".encode("ascii"))
        objects.append(f"<< /Length {len(content)} >>\nstream\n".encode("ascii") + content + b"endstream")
    font = len(objects) + 1
    objects.append(b"<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>")
    objects = [body.replace(b"FONT", str(font).encode()) for body in objects]
    objects[1] = f"<< /Type /Pages /Kids [{' '.join(kids)}] /Count {len(kids)} >>".encode("ascii")
    document = bytearray(b"%PDF-1.4\n")
    offsets = []
    for number, body in enumerate(objects, 1):
        offsets.append(len(document))
        document.extend(f"{number} 0 obj\n".encode("ascii") + body + b"\nendobj\n")
    xref = len(document)
    document.extend(f"xref\n0 {len(objects) + 1}\n0000000000 65535 f \n".encode("ascii"))
    document.extend(b"".join(f"{offset:010d} 00000 n \n".encode("ascii") for offset in offsets))
    document.extend(f"trailer\n<< /Size {len(objects) + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n".encode("ascii"))
    return bytes(document)


def _xml(text: str) -> str:
    return text.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def docx(paragraphs: list[str]) -> bytes:
    from io import BytesIO
    buffer = BytesIO()
    with ZipFile(buffer, "w", ZIP_DEFLATED) as archive:
        archive.writestr("[Content_Types].xml",
                         '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
                         '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
                         '<Override PartName="/word/document.xml" ContentType='
                         '"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>')
        archive.writestr("_rels/.rels",
                         '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">'
                         '<Relationship Id="r1" Type="http://schemas.openxmlformats.org/officeDocument/2006/'
                         'relationships/officeDocument" Target="word/document.xml"/></Relationships>')
        body = "".join(f"<w:p><w:r><w:t>{_xml(p)}</w:t></w:r></w:p>" for p in paragraphs)
        archive.writestr("word/document.xml",
                         '<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">'
                         f"<w:body>{body}</w:body></w:document>")
    return buffer.getvalue()


def xlsx(rows: list[list]) -> bytes:
    from io import BytesIO
    main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main"
    rels = "http://schemas.openxmlformats.org/officeDocument/2006/relationships"
    package = "http://schemas.openxmlformats.org/package/2006/relationships"
    content = "http://schemas.openxmlformats.org/package/2006/content-types"
    cells = []
    for r, row in enumerate(rows, 1):
        values = []
        for c, value in enumerate(row):
            ref = f"{chr(65 + c)}{r}"
            if isinstance(value, str):
                values.append(f'<c r="{ref}" t="inlineStr"><is><t>{_xml(value)}</t></is></c>')
            else:
                values.append(f'<c r="{ref}"><v>{value:.2f}</v></c>' if isinstance(value, float) else f'<c r="{ref}"><v>{value}</v></c>')
        cells.append(f'<row r="{r}">{"".join(values)}</row>')
    buffer = BytesIO()
    with ZipFile(buffer, "w") as file:
        file.writestr("[Content_Types].xml", f'<Types xmlns="{content}"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>')
        file.writestr("_rels/.rels", f'<Relationships xmlns="{package}"><Relationship Id="rId1" Type="{rels}/officeDocument" Target="xl/workbook.xml"/></Relationships>')
        file.writestr("xl/workbook.xml", f'<workbook xmlns="{main}" xmlns:r="{rels}"><sheets><sheet name="Sheet1" sheetId="1" r:id="rId1"/></sheets></workbook>')
        file.writestr("xl/_rels/workbook.xml.rels", f'<Relationships xmlns="{package}"><Relationship Id="rId1" Type="{rels}/worksheet" Target="worksheets/sheet1.xml"/></Relationships>')
        file.writestr("xl/worksheets/sheet1.xml", f'<worksheet xmlns="{main}"><sheetData>{"".join(cells)}</sheetData></worksheet>')
    return buffer.getvalue()


def write(root: Path) -> None:
    for name, files in (("Apartment", APARTMENT), ("Studio", STUDIO)):
        folder = root / name
        folder.mkdir(parents=True, exist_ok=False)
        for file, value in files.items():
            target = folder / file
            if file.endswith(".pdf"):
                target.write_bytes(pdf(value))
            elif file.endswith(".docx"):
                target.write_bytes(docx(value))
            elif file.endswith(".xlsx"):
                target.write_bytes(xlsx(value))
            else:
                target.write_text(value, encoding="utf-8")
    (root / "cases.json").write_text(json.dumps(CASES, indent=1), encoding="utf-8")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
