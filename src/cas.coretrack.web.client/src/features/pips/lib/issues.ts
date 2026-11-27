/**
 * The PIP's performance-issue cards (BR-PIP-002) as the form holds them, and the server's index-keyed 400s mapped
 * back onto them. Every card is posted, in order, so `Issues[i]` on the server is card `i` here; the server drops a
 * card with both fields empty. Pure: no React.
 */
import { ApiError } from "@shared/api/httpClient";
import { isEmptyRichText, isRichHtml, plainTextToHtml } from "@shared/coretrack/lib/richText";
import type { PipIssueDto, PipIssueRequest } from "@features/pips/types";

/** One card on the form: two rich-text fields. */
export interface IssueCardValue {
  issue: string;
  issueDetails: string;
}

/** `PipRules.MaxIssues`, used until `GET /form` answers. */
export const DEFAULT_MAX_ISSUES = 20;

/**
 * True when a rich value has nothing in it (Quill's `<p><br></p>` is empty; an image or a table alone is content),
 * as the server's `RichText.IsEmpty`. Plain text is judged as the paragraphs the server turns it into.
 *
 * @example
 * isBlankRich("<p><br></p>") // → true
 * isBlankRich("")            // → true
 * isBlankRich("<p>Late</p>") // → false
 */
export function isBlankRich(value: string | null | undefined): boolean {
  const text = value ?? "";
  if (text.trim() === "") return true;
  return isEmptyRichText(isRichHtml(text) ? text : plainTextToHtml(text));
}

/** `count` empty cards (a new PIP starts with `defaultIssueCount`). */
export function emptyIssues(count: number): IssueCardValue[] {
  return Array.from({ length: Math.max(0, count) }, () => ({ issue: "", issueDetails: "" }));
}

/** An existing PIP's issues as cards, for the edit form. */
export function issuesFromDetail(issues: readonly PipIssueDto[]): IssueCardValue[] {
  return issues.map((row) => ({ issue: row.issue, issueDetails: row.issueDetails ?? "" }));
}

/** The cards as posted, all of them in order (the server drops the empty ones). */
export function toIssueRequests(cards: readonly IssueCardValue[]): PipIssueRequest[] {
  return cards.map((card) => ({ issue: card.issue, issueDetails: card.issueDetails }));
}

/** True when at least one card has both fields filled (the server's "at least one" rule). */
export function hasCompleteIssue(cards: readonly IssueCardValue[]): boolean {
  return cards.some((card) => !isBlankRich(card.issue) && !isBlankRich(card.issueDetails));
}

const ISSUE_KEY = /^Issues\[(\d+)\]\.(Issue|IssueDetails)$/i;

/**
 * The server's 400 keys for issue cards renamed to the form's field paths, so `applyServerErrors` can place them:
 * `Issues[2].IssueDetails` → `issues.2.issueDetails`. Other keys and other errors pass through unchanged.
 *
 * @example
 * remapIssueErrors(new ApiError("…", 400, { "Issues[0].Issue": ["Performance Issue is required"] })).errors
 * // → { "issues.0.issue": ["Performance Issue is required"] }
 */
export function remapIssueErrors(error: unknown): unknown {
  if (!(error instanceof ApiError) || !error.isValidation) return error;
  const errors: Record<string, string[]> = {};
  for (const [key, messages] of Object.entries(error.errors ?? {})) {
    const match = ISSUE_KEY.exec(key);
    const renamed = match ? `issues.${match[1]}.${match[2].toLowerCase() === "issue" ? "issue" : "issueDetails"}` : key;
    errors[renamed] = [...(errors[renamed] ?? []), ...messages];
  }
  return new ApiError(error.message, error.status, errors);
}

/** Every card's field paths, for `applyServerErrors`' list of fields the form has. */
export function issueFieldNames(cards: readonly IssueCardValue[]): string[] {
  return cards.flatMap((_, index) => [`issues.${index}.issue`, `issues.${index}.issueDetails`]);
}
