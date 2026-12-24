import { useState, type ChangeEvent, type FormEvent } from 'react'
import { maxUploadBytes, requestUploadTicket, uploadToBlob } from '../api/requests'
import { linesOfBusiness, type LineOfBusiness, type ReviewUrgency } from '../types'

interface UploadPanelProps {
    onRequestCreated: (requestId: string) => void
}

export function UploadPanel({ onRequestCreated }: UploadPanelProps) {
    const [file, setFile] = useState<File | null>(null)
    const [line, setLine] = useState<LineOfBusiness>('medicare')
    const [urgency, setUrgency] = useState<ReviewUrgency>('standard')
    const [progress, setProgress] = useState<number | null>(null)
    const [message, setMessage] = useState<string | null>(null)
    const [error, setError] = useState<string | null>(null)

    const busy = progress !== null

    const chooseFile = (event: ChangeEvent<HTMLInputElement>) => {
        const selected = event.target.files?.[0] ?? null
        setMessage(null)

        if (selected && selected.size > maxUploadBytes) {
            setError('The file is larger than 20 MB.')
            setFile(null)
            return
        }

        setError(null)
        setFile(selected)
    }

    const submit = async (event: FormEvent) => {
        event.preventDefault()
        if (!file || busy) {
            return
        }

        setError(null)
        setMessage(null)
        setProgress(0)

        try {
            const ticket = await requestUploadTicket(file, line, urgency)
            // Open the live stream before the upload, so the first events are not missed.
            onRequestCreated(ticket.requestId)
            await uploadToBlob(ticket, file, setProgress)
            setMessage('Uploaded. The workflow starts automatically.')
        } catch (cause) {
            setError(cause instanceof Error ? cause.message : 'The upload failed.')
        } finally {
            setProgress(null)
        }
    }

    return (
        <form onSubmit={submit} className="rounded-lg border border-slate-200 bg-white p-6">
            <h2 className="text-lg font-semibold">New authorization request</h2>

            <label className="mt-4 block text-sm font-medium" htmlFor="request-file">
                Request document (PDF, up to 20 MB)
            </label>
            <input
                id="request-file"
                type="file"
                accept="application/pdf,.pdf"
                onChange={chooseFile}
                disabled={busy}
                className="mt-1 block w-full text-sm file:mr-3 file:rounded-md file:border-0 file:bg-slate-100 file:px-3 file:py-2 file:text-sm file:font-medium hover:file:bg-slate-200"
            />

            <label className="mt-4 block text-sm font-medium" htmlFor="line-of-business">
                Plan type
            </label>
            <select
                id="line-of-business"
                value={line}
                onChange={(event) => setLine(event.target.value as LineOfBusiness)}
                disabled={busy}
                className="mt-1 w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm capitalize"
            >
                {linesOfBusiness.map((name) => (
                    <option key={name} value={name}>
                        {name}
                    </option>
                ))}
            </select>

            <label className="mt-4 block text-sm font-medium" htmlFor="urgency">
                Urgency
            </label>
            <select
                id="urgency"
                value={urgency}
                onChange={(event) => setUrgency(event.target.value as ReviewUrgency)}
                disabled={busy}
                className="mt-1 w-full rounded-md border border-slate-300 bg-white px-3 py-2 text-sm"
            >
                <option value="standard">Standard (7 days)</option>
                <option value="expedited">Expedited (72 hours)</option>
            </select>

            <button
                type="submit"
                disabled={!file || busy}
                className="mt-6 w-full rounded-md bg-blue-700 px-4 py-2 text-sm font-medium text-white hover:bg-blue-800 disabled:cursor-not-allowed disabled:bg-slate-300 disabled:text-slate-600"
            >
                {busy ? `Uploading ${progress}%` : 'Submit request'}
            </button>

            <div aria-live="polite" className="mt-3 text-sm">
                {message && <p className="text-emerald-700">{message}</p>}
                {error && <p className="text-red-700">{error}</p>}
            </div>
        </form>
    )
}