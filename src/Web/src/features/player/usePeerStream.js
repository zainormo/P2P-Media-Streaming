import { useEffect, useState } from 'react'

const base = import.meta.env.VITE_STREAM_URL ?? 'http://localhost:8090'

export function usePeerStream(mediaId) {
  const [status, setStatus] = useState(null)
  const [peerRunning, setPeerRunning] = useState(null)
  const [retryToken, setRetryToken] = useState(0)

  useEffect(() => {
    let active = true
    setPeerRunning(null)
    setStatus(null)
    if (!mediaId) return () => { active = false }
    const fetchStatus = () => {
      fetch(`${base}/status/${encodeURIComponent(mediaId)}`, { cache: 'no-store' })
        .then(async res => {
          if (active) setPeerRunning(true)
          if (res.ok) setStatus(await res.json())
          else setStatus(null)
        })
        .catch(() => {
          if (active) { setStatus(null); setPeerRunning(false) }
        })
    }

    fetchStatus()
    const timer = setInterval(fetchStatus, 2000)
    return () => {
      active = false
      clearInterval(timer)
    }
  }, [mediaId, retryToken])

  return { src: mediaId ? `${base}/${encodeURIComponent(mediaId)}` : '', status, peerRunning, retryToken, retry: () => setRetryToken(x => x + 1) }
}
