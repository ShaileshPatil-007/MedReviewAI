import { useEffect, useState } from 'react'
import { fetchCase, simulateWorkflow } from './api/requests'
import { EventTimeline } from './components/EventTimeline'
import { RecommendationReport } from './components/RecommendationReport'
import { ReviewerForm } from './components/ReviewerForm'
import { UploadPanel } from './components/UploadPanel'
import { useRequestStream } from './hooks/useRequestStream'
import type { ReviewCase, ReviewRecommendation } from './types'

const requestIdPattern = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i

/** The request ID lives in the URL fragment, so a refresh returns to the same request. */
function readRequestIdFromUrl(): string | null {
    const candidate = window.location.hash.slice(1)
    return requestIdPattern.test(candidate) ? candidate.toLowerCase() : null
}

export default function App() {
    const [requestId, setRequestId] = useState<string | null>(readRequestIdFromUrl)
    const [stored, setStored] = useState<ReviewCase | null>(null)
    const [simulationError, setSimulationError] = useState<string | null>(null)
    const { events, status } = useRequestStream(requestId)

    // Reload the stored case when the page opens, when a recommendation arrives, and when
    // another reviewer decides. Counting those events gives the effect one simple trigger.
    const milestones = events.filter(
        (event) => event.kind === 'recommendationReady' || event.kind === 'reviewerDecided',
    ).length

    useEffect(() => {
        if (requestId === null) {
            return
        }

        let ignore = false
        fetchCase(requestId)
            .then((reviewCase) => {
                if (!ignore && reviewCase) {
                    setStored(reviewCase)
                }
            })
            .catch(() => {
                // The live timeline still works without the stored case.
            })

        return () => {
            ignore = true
        }
    }, [requestId, milestones])

    const openRequest = (id: string) => {
        window.history.replaceState(null, '', `#${id}`)
        setSimulationError(null)
        setStored(null)
        setRequestId(id)
    }

    const simulate = async () => {
        const id = crypto.randomUUID()
        openRequest(id)
        try {
            await simulateWorkflow(id)
        } catch (cause) {
            setSimulationError(cause instanceof Error ? cause.message : 'The simulation failed.')
        }
    }

    const live = events.findLast((event) => event.kind === 'recommendationReady')?.payload as
        | ReviewRecommendation
        | undefined
    const recommendation = stored?.recommendation ?? live ?? null
    const decision = stored?.decision ?? null

    return (
        <div className="mx-auto max-w-6xl px-4 py-8">
            <header className="mb-8">
                <h1 className="text-2xl font-semibold">MedReviewAI</h1>
                <p className="mt-1 text-sm break-all text-slate-600">
                    {requestId ? `Request ${requestId}` : 'The system recommends. A person decides.'}
                </p>
            </header>

            <div className="grid items-start gap-6 lg:grid-cols-[20rem_1fr]">
                <div className="space-y-4">
                    <UploadPanel onRequestCreated={openRequest} />
                    {import.meta.env.DEV && (
                        <div className="rounded-lg border border-dashed border-slate-300 p-4 text-sm">
                            <button type="button" onClick={simulate} className="font-medium text-blue-700 hover:underline">
                                Simulate a workflow
                            </button>
                            <p className="mt-1 text-slate-600">Development only. Sends scripted events through Service Bus.</p>
                            {simulationError && <p className="mt-2 text-red-700">{simulationError}</p>}
                        </div>
                    )}
                </div>

                <main className="min-w-0 space-y-6">
                    {recommendation && <RecommendationReport recommendation={recommendation} decision={decision} />}
                    {recommendation && requestId && (
                        <ReviewerForm
                            key={requestId}
                            requestId={requestId}
                            decision={decision}
                            onDecided={(saved) => setStored({ recommendation, decision: saved })}
                        />
                    )}
                    <EventTimeline events={events} status={status} />
                </main>
            </div>
        </div>
    )
}