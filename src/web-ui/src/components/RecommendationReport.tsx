import type { CriterionStatus, RecommendedAction, ReviewerDecision, ReviewRecommendation } from '../types'
import { DeadlineBadge } from './DeadlineBadge'

const actionLabels: Record<RecommendedAction, string> = {
    approvalRecommended: 'Approval recommended',
    clinicalReviewRequired: 'Clinical review required',
    moreInformationNeeded: 'More information needed',
}

const actionStyles: Record<RecommendedAction, string> = {
    approvalRecommended: 'text-emerald-700',
    clinicalReviewRequired: 'text-blue-800',
    moreInformationNeeded: 'text-amber-800',
}

const statusLabels: Record<CriterionStatus, string> = {
    met: 'Met',
    notMet: 'Not met',
    unclear: 'Unclear',
}

const statusStyles: Record<CriterionStatus, string> = {
    met: 'text-emerald-700',
    notMet: 'text-red-700',
    unclear: 'text-amber-800',
}

function TextList({ title, items }: { title: string; items: string[] }) {
    if (items.length === 0) {
        return null
    }

    return (
        <>
            <h3 className="mt-6 font-semibold">{title}</h3>
            <ul className="mt-2 list-disc space-y-1 pl-5 text-sm">
                {items.map((item) => (
                    <li key={item}>{item}</li>
                ))}
            </ul>
        </>
    )
}

interface RecommendationReportProps {
    recommendation: ReviewRecommendation
    decision: ReviewerDecision | null
}

export function RecommendationReport({ recommendation, decision }: RecommendationReportProps) {
    return (
        <section className="rounded-lg border border-slate-200 bg-white p-6">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
                <h2 className={`text-2xl font-semibold ${actionStyles[recommendation.action]}`}>
                    {actionLabels[recommendation.action]}
                </h2>
                <DeadlineBadge dueAt={recommendation.dueAt} decidedAt={decision?.decidedAt ?? null} />
            </div>
            <p className="mt-1 text-sm text-slate-600">
                {recommendation.patientName}, {recommendation.procedureDescription} ({recommendation.procedureCode})
            </p>
            <p className="mt-4 max-w-prose">{recommendation.summary}</p>

            <TextList title="Why a person must review this" items={recommendation.reviewReasons} />
            <TextList title="Missing information" items={recommendation.missingInformation} />

            {recommendation.coverage && (
                <>
                    <h3 className="mt-6 font-semibold">Coverage</h3>
                    <p className="mt-2 text-sm">{recommendation.coverage.detail}</p>
                </>
            )}

            {recommendation.criteria.length > 0 && (
                <>
                    <h3 className="mt-6 font-semibold">Policy criteria</h3>
                    <div className="mt-2 overflow-x-auto">
                        <table className="w-full text-left text-sm">
                            <thead className="border-b border-slate-300 text-slate-600">
                                <tr>
                                    <th className="py-2 pr-4 font-medium">Criterion</th>
                                    <th className="py-2 pr-4 font-medium">Status</th>
                                    <th className="py-2 font-medium">Evidence from the request</th>
                                </tr>
                            </thead>
                            <tbody className="divide-y divide-slate-100 align-top">
                                {recommendation.criteria.map((criterion) => (
                                    <tr key={criterion.criterionId}>
                                        <td className="py-2 pr-4">
                                            {criterion.requirement}
                                            <span className="block text-slate-500">
                                                {criterion.criterionId}
                                                {criterion.citation && `, ${criterion.citation.documentName}`}
                                            </span>
                                        </td>
                                        <td className={`py-2 pr-4 font-medium whitespace-nowrap ${statusStyles[criterion.status]}`}>
                                            {statusLabels[criterion.status]}
                                        </td>
                                        <td className="py-2">{criterion.evidence || 'None found'}</td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                </>
            )}
        </section>
    )
}