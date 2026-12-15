// Mirrors the JSON of the Cases and Triage APIs.
export type CaseStatus = 'Submitted' | 'Triaged' | 'PendingHumanReview' | 'Closed';

export const priorities = ['Low', 'Normal', 'High', 'Urgent'] as const;
export type Priority = (typeof priorities)[number];

export interface TriageDecision {
  procedureCode: string;
  priority: Priority;
  summary: string;
  confidence: number;
  missingInformation: string[];
}

export interface Case {
  id: string;
  reference: string;
  applicantName: string;
  applicantEmail: string;
  subject: string;
  description: string;
  submittedAt: string;
  status: CaseStatus;
  triage: TriageDecision | null;
  triagedByHuman: boolean;
  history: { status: CaseStatus; at: string; reason: string }[];
}

export interface Procedure {
  code: string;
  name: string;
  department: string;
  requiredInformation: string[];
  legalDeadlineDays: number;
}

export type NewCase = Pick<Case, 'applicantName' | 'applicantEmail' | 'subject' | 'description'>;

export interface Review {
  id: string;
  procedureCode: string;
  priority: Priority;
  summary: string;
  reviewer: string;
}

export const statusLabels: Record<CaseStatus, string> = {
  Submitted: 'Being triaged',
  Triaged: 'Accepted',
  PendingHumanReview: 'Waiting for a civil servant',
  Closed: 'Closed',
};
