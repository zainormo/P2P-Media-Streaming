import { useEffect, useState } from 'react'

const base = import.meta.env.VITE_STREAM_URL ?? 'http://localhost:8090'

export function usePeerStream(mediaId) {
  const [status, setStatus] = useState(null)

  useEffect(() => {
    let active = true
    const fetchStatus = () => {
      fetch(`${base}/status/${encodeURIComponent(mediaId)}`)
        .then((res) => (res.ok ? res.json() : null))
        .then((data) => {
          if (active) setStatus(data)
        })
        .catch(() => {
          if (active) setStatus(null)
        })
    }

    fetchStatus()
    const timer = setInterval(fetchStatus, 2000)
    return () => {
      active = false
      clearInterval(timer)
    }
  }, [mediaId])

  return { src: `${base}/${encodeURIComponent(mediaId)}`, status }
}
