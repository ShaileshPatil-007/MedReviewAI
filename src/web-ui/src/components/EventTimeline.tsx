import type { StreamStatus } from '../hooks/useRequestStream'
import type { WorkflowEvent, WorkflowEventKind } from '../types'

const kindLabels: Record<WorkflowEventKind, string> = {
    ingestionStarted: 'Ingestion',
    ingestionCompleted: 'Ingestion',
    agentStarted: 'Started',
    toolCall: 'Tool call',
    toolResult: 'Tool result',
    agentCompleted: 'Completed',
    recommendationReady: 'Recommendation',
    reviewerDecided: 'Reviewer',
    failed: 'Failed',
}

const kindStyles: Record<WorkflowEventKind, string> = {
    ingestionStarted: 'bg-slate-100 text-slate-700',
    ingestionCompleted: 'bg-slate-100 text-slate-700',
    agentStarted: 'bg-blue-100 text-blue-800',
    toolCall: 'bg-amber-100 text-amber-900',
    toolResult: 'bg-amber-100 text-amber-900',
    agentCompleted: 'bg-emerald-100 text-emerald-800',
    recommendationReady: 'bg-blue-800 text-white',
    reviewerDecided: 'bg-slate-800 text-white',
    failed: 'bg-red-100 text-red-800',
}

const statusLabels: Record<StreamStatus, string> = {
    idle: 'Not connected',
    connecting: 'Connecting',
    live: 'Live',
    reconnecting: 'Reconnecting',
    disconnected: 'Disconnected. Reload the page to continue.',
}

const timeFormat = new Intl.DateTimeFormat(undefined, { timeStyle: 'medium' })

interface EventTimelineProps {
    events: WorkflowEvent[]
    status: StreamStatus
}

export function EventTimeline({ events, status }: EventTimelineProps) {
    return (
        <section className="rounded-lg border border-slate-200 bg-white p-6">
            <div className="flex items-center justify-between gap-4">
                <h2 className="text-lg font-semibold">Agent workflow</h2>
                <span role="status" className="text-sm text-slate-600">
                    {statusLabels[status]}
                </span>
            </div>

            {events.length === 0 ? (
                <p className="mt-4 text-sm text-slate-600">Events appear here as soon as processing starts.</p>
            ) : (
                <ol className="mt-4 divide-y divide-slate-100">
                    {events.map((event) => (
                        <li key={event.eventId} className="flex flex-col gap-1 py-3 sm:flex-row sm:gap-4">
                            <time dateTime={event.occurredAt} className="w-28 shrink-0 text-sm text-slate-500 tabular-nums">
                                {timeFormat.format(new Date(event.occurredAt))}
                            </time>
                            <div className="min-w-0 flex-1">
                                <div className="flex flex-wrap items-center gap-2 text-sm">
                                    <span className={`rounded px-2 py-0.5 text-xs font-medium ${kindStyles[event.kind]}`}>
                                        {kindLabels[event.kind]}
                                    </span>
                                    <span className="text-slate-600">{event.source}</span>
                                </div>
                                <p className="mt-1 text-sm font-medium break-words">{event.title}</p>
                                {event.detail && <p className="text-sm text-slate-600 break-words">{event.detail}</p>}
                                {event.kind === 'toolCall' && event.payload != null && (
                                    <pre className="mt-2 overflow-x-auto rounded bg-slate-900 p-3 text-xs text-slate-100">
                                        {JSON.stringify(event.payload, null, 2)}
                                    </pre>
                                )}
                            </div>
                        </li>
                    ))}
                </ol>
            )}
        </section>
    )
}