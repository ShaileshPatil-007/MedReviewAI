import { useState, type FormEvent } from 'react'
import { submitDecision } from '../api/requests'
import type { ReviewerDecision, ReviewerOutcome } from '../types'

const outcomes: { value: ReviewerOutcome; label: string; doneLabel: string }[] = [
    { value: 'approved', label: 'Approve', doneLabel: 'Approved' },
    { value: 'moreInformationRequested', label: 'Request more information', doneLabel: 'More information requested' },
    { value: 'denied', label: 'Deny', doneLabel: 'Denied' },
]

interface ReviewerFormProps {
    requestId: string
    decision: ReviewerDecision | null
    onDecided: (decision: ReviewerDecision) => void
}

export function ReviewerForm({ requestId, decision, onDecided }: ReviewerFormProps) {
    // Nothing is preselected. A default would nudge the reviewer toward one answer.
    const [outcome, setOutcome] = useState<ReviewerOutcome | null>(null)
    const [reviewerName, setReviewerName] = useState('')
    const [reason, setReason] = useState('')
    const [saving, setSaving] = useState(false)
    const [error, setError] = useState<string | null>(null)

    if (decision) {
        return (
            <section className="rounded-lg border border-slate-200 bg-white p-6">
                <h2 className="text-lg font-semibold">
                    {outcomes.find((option) => option.value === decision.outcome)?.doneLabel}
                </h2>
                <p className="mt-1 text-sm text-slate-600">
                    {decision.reviewerName}, {new Date(decision.decidedAt).toLocaleString()}
                </p>
                {decision.reason && <p className="mt-3 max-w-prose">{decision.reason}</p>}
            </section>
        )
    }

    const reasonRequired = outcome !== null && outcome !== 'approved'

    const submit = async (event: FormEvent) => {
        event.preventDefault()
        if (outcome === null || saving) {
            return
        }

        setSaving(true)
        setError(null)
        try {
            onDecided(await submitDecision(requestId, outcome, reviewerName, reason))
        } catch (cause) {
            setError(cause instanceof Error ? cause.message : 'The decision was not saved.')
        } finally {
            setSaving(false)
        }
    }

    return (
        <form onSubmit={submit} className="rounded-lg border border-slate-200 bg-white p-6">
            <fieldset disabled={saving}>
                <legend className="text-lg font-semibold">Reviewer decision</legend>

                <div className="mt-4 flex flex-wrap gap-x-6 gap-y-2">
                    {outcomes.map((option) => (
                        <label key={option.value} className="flex items-center gap-2 text-sm">
                            <input
                                type="radio"
                                name="outcome"
                                required
                                checked={outcome === option.value}
                                onChange={() => setOutcome(option.value)}
                            />
                            {option.label}
                        </label>
                    ))}
                </div>

                <label className="mt-4 block text-sm font-medium" htmlFor="reviewer-name">
                    Your name
                </label>
                <input
                    id="reviewer-name"
                    required
                    minLength={2}
                    maxLength={100}
                    value={reviewerName}
                    onChange={(event) => setReviewerName(event.target.value)}
                    className="mt-1 w-full max-w-sm rounded-md border border-slate-300 px-3 py-2 text-sm"
                />

                <label className="mt-4 block text-sm font-medium" htmlFor="reason">
                    Reason {reasonRequired ? '(required, at least 20 characters)' : '(optional)'}
                </label>
                <textarea
                    id="reason"
                    rows={3}
                    required={reasonRequired}
                    minLength={reasonRequired ? 20 : undefined}
                    maxLength={2000}
                    value={reason}
                    onChange={(event) => setReason(event.target.value)}
                    className="mt-1 w-full rounded-md border border-slate-300 px-3 py-2 text-sm"
                />

                <button
                    type="submit"
                    disabled={outcome === null}
                    className="mt-4 rounded-md bg-blue-700 px-4 py-2 text-sm font-medium text-white hover:bg-blue-800 disabled:cursor-not-allowed disabled:bg-slate-300 disabled:text-slate-600"
                >
                    {saving ? 'Saving' : 'Save decision'}
                </button>
                {error && (
                    <p role="alert" className="mt-3 text-sm text-red-700">
                        {error}
                    </p>
                )}
            </fieldset>
        </form>
    )
}