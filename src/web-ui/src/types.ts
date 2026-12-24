export const linesOfBusiness = ['medicare', 'medicaid'] as const
export type LineOfBusiness = (typeof linesOfBusiness)[number]

export type ReviewUrgency = 'standard' | 'expedited'

export type WorkflowEventKind =
    | 'ingestionStarted'
    | 'ingestionCompleted'
    | 'agentStarted'
    | 'toolCall'
    | 'toolResult'
    | 'agentCompleted'
    | 'recommendationReady'
    | 'reviewerDecided'
    | 'failed'

export interface WorkflowEvent {
    eventId: string
    requestId: string
    kind: WorkflowEventKind
    source: string
    title: string
    detail: string | null
    payload: unknown
    occurredAt: string
}

export type RecommendedAction = 'approvalRecommended' | 'clinicalReviewRequired' | 'moreInformationNeeded'
export type CriterionStatus = 'met' | 'notMet' | 'unclear'

export interface CriterionAssessment {
    criterionId: string
    requirement: string
    status: CriterionStatus
    evidence: string
    citation: { documentName: string; section: string } | null
}

export interface ReviewRecommendation {
    requestId: string
    lineOfBusiness: LineOfBusiness
    urgency: ReviewUrgency
    receivedAt: string
    dueAt: string
    action: RecommendedAction
    patientName: string
    procedureCode: string
    procedureDescription: string
    summary: string
    coverage: { memberFound: boolean; coverageActive: boolean; serviceCovered: boolean; detail: string } | null
    criteria: CriterionAssessment[]
    missingInformation: string[]
    reviewReasons: string[]
    createdAt: string
}

export type ReviewerOutcome = 'approved' | 'denied' | 'moreInformationRequested'

export interface ReviewerDecision {
    requestId: string
    outcome: ReviewerOutcome
    reason: string
    reviewerName: string
    decidedAt: string
}

export interface ReviewCase {
    recommendation: ReviewRecommendation
    decision: ReviewerDecision | null
}

export interface UploadTicket {
    requestId: string
    uploadUrl: string
    expiresAt: string
}