// Mirrors the API contract (backend/src/ClaimsWorkbench.Api/Contracts/Dtos.cs).

export const CLAIM_STATUSES = [
  'New', 'Triage', 'Investigating', 'Approved', 'Settled', 'Closed', 'Rejected', 'WaitingForInformation',
] as const;
export type ClaimStatus = (typeof CLAIM_STATUSES)[number];
export type ClaimType = 'Motor' | 'Property';
export type Priority = 'Low' | 'Medium' | 'High';
export type MessageStatus = 'Pending' | 'Sent' | 'Failed';

export interface ClaimQuery {
  status?: ClaimStatus | '';
  adjusterId?: number | null;
  type?: ClaimType | '';
  priority?: Priority | '';
  overdue?: boolean;
  q?: string;
  sort?: string;
  page: number;
  pageSize: number;
}

export interface CreateFnolRequest {
  policyId: number;
  claimantName: string;
  claimantEmail: string;
  claimantPhone: string;
  lossDate: string;
  description: string;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface ClaimSummary {
  id: number;
  claimNumber: string;
  type: ClaimType;
  status: ClaimStatus;
  priority: Priority;
  claimantName: string;
  policyNumber: string;
  adjusterId: number | null;
  adjusterName: string | null;
  reserve: number;
  paid: number;
  outstanding: number;
  lossDate: string;
  reportedDate: string;
  updatedAt: string;
  ageDays: number;
  isOverdue: boolean;
  version: number;
}

export interface Claimant { id: number; fullName: string; email: string; phone: string }
export interface Policy {
  id: number; policyNumber: string; market: string; coverType: ClaimType;
  coverageLimit: number; excess: number; startDate: string; endDate: string;
}
export interface Repairer { id: number; name: string; email: string; city: string }
export interface Adjuster { id: number; name: string; email: string }
export interface ClaimEvent { id: number; type: string; summary: string; actor: string; occurredAt: string }
export interface ClaimDocument {
  id: number; fileName: string; contentType: string; sizeBytes: number; category: string;
  uploadedBy: string; uploadedAt: string;
}
export interface RepairerMessage {
  id: number; repairerId: number; repairerName: string; body: string; sentBy: string;
  createdAt: string; status: MessageStatus; attempts: number; deliveredAt: string | null; lastError: string | null;
}

export interface ClaimDetail {
  summary: ClaimSummary;
  description: string;
  claimant: Claimant;
  policy: Policy;
  repairer: Repairer | null;
  policyHeadroom: number;
  allowedTransitions: ClaimStatus[];
  events: ClaimEvent[];
  documents: ClaimDocument[];
  messages: RepairerMessage[];
}

export interface WorkbenchSummary {
  openClaims: number;
  overdueClaims: number;
  highPriorityOpen: number;
  totalReserve: number;
  totalPaid: number;
  outstandingExposure: number;
  byStatus: { status: ClaimStatus; count: number }[];
  generatedAt: string;
}
