import { useEffect, useState } from 'react'

const minute = 60_000
const hour = 60 * minute
const day = 24 * hour

function describe(remaining: number): string {
    const amount = Math.abs(remaining)
    const text =
        amount >= 2 * day
            ? `${Math.floor(amount / day)} days`
            : `${Math.floor(amount / hour)} h ${Math.floor((amount % hour) / minute)} min`
    return remaining >= 0 ? `${text} left to decide` : `Overdue by ${text}`
}

/** Counts down to the decision deadline and stops when a reviewer has decided. */
export function DeadlineBadge({ dueAt, decidedAt }: { dueAt: string; decidedAt: string | null }) {
    const [now, setNow] = useState(() => Date.now())
    const due = Date.parse(dueAt)

    useEffect(() => {
        if (decidedAt !== null) {
            return
        }
        const timer = setInterval(() => setNow(Date.now()), minute / 2)
        return () => clearInterval(timer)
    }, [decidedAt])

    if (decidedAt !== null) {
        const onTime = Date.parse(decidedAt) <= due
        return (
            <span className={`text-sm font-medium ${onTime ? 'text-emerald-700' : 'text-red-700'}`}>
                {onTime ? 'Decided on time' : 'Decided after the deadline'}
            </span>
        )
    }

    const remaining = due - now
    const style = remaining < 0 ? 'text-red-700' : remaining < day ? 'text-amber-800' : 'text-slate-700'

    return (
        <time dateTime={dueAt} title={new Date(due).toLocaleString()} className={`text-sm font-medium ${style}`}>
            {describe(remaining)}
        </time>
    )
}