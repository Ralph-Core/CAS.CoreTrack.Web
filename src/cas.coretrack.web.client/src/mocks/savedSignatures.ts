import { HttpResponse, http } from "msw";
import type { SavedSignatureDto } from "@shared/coretrack/api/savedSignatures";
import { MAX_SAVED_SIGNATURES } from "@shared/coretrack/api/savedSignatures";
import { signatureProblem } from "@shared/coretrack/lib/signatureImage";

/**
 * Mirrors SavedSignatureService: mine only, newest first, 3 active at most (409 with the
 * server's wording), soft delete (404 when missing or already deleted), and the D5 image
 * rules as a field-keyed 400. Shape only: the real contract is checked against the API.
 */
type Row = SavedSignatureDto & { isDeleted: boolean };

let rows: Row[] = [];
let nextId = 1;

/** Manila wall clock without an offset, as IDateTimeProvider.Now serialises. */
function manilaNow(): string {
  return new Date(Date.now() + 8 * 60 * 60 * 1000).toISOString().slice(0, 19);
}

export const savedSignatureHandlers = [
  http.get("/api/saved-signatures", () => {
    const mine = rows
      .filter((row) => !row.isDeleted)
      .sort((a, b) => b.id - a.id)
      .map(({ isDeleted: _deleted, ...dto }) => dto);
    return HttpResponse.json({ isSuccess: true, message: "", data: mine });
  }),

  http.post("/api/saved-signatures", async ({ request }) => {
    const body = (await request.json()) as { signature?: string };
    const problem = signatureProblem(body.signature);
    if (problem) {
      return HttpResponse.json(
        { isSuccess: false, message: "One or more validation errors occurred.", errors: { Signature: [problem] } },
        { status: 400 },
      );
    }
    if (rows.filter((row) => !row.isDeleted).length >= MAX_SAVED_SIGNATURES) {
      return HttpResponse.json(
        {
          isSuccess: false,
          message: `You can keep at most ${MAX_SAVED_SIGNATURES} saved signatures. Delete one before adding another.`,
        },
        { status: 409 },
      );
    }
    const created: Row = { id: nextId++, signature: body.signature!, createdAt: manilaNow(), isDeleted: false };
    rows = [...rows, created];
    const { isDeleted: _deleted, ...dto } = created;
    return HttpResponse.json({ isSuccess: true, message: "Signature saved.", data: dto });
  }),

  http.delete("/api/saved-signatures/:id", ({ params }) => {
    const id = Number(params.id);
    const found = rows.find((row) => row.id === id && !row.isDeleted);
    if (!found) {
      return HttpResponse.json(
        { isSuccess: false, message: `EmployeeSavedSignature with id ${id} was not found.` },
        { status: 404 },
      );
    }
    rows = rows.map((row) => (row.id === id ? { ...row, isDeleted: true } : row));
    return HttpResponse.json({ isSuccess: true, message: "Signature deleted." });
  }),
];
