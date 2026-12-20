import { useEffect, useRef, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import Navbar from '../../shared/components/Navbar'
import Footer from '../../shared/components/Footer'
import { getMediaItem, getMyRatings, saveRating } from '../browse/browseApi'
import { usePeerStream } from './usePeerStream'

const progressKey = 'stremix-progress'
const readProgress = () => { try { return JSON.parse(localStorage.getItem(progressKey) || '{}') } catch { return {} } }

export default function Player() {
  const { id } = useParams()
  const [media, setMedia] = useState(null)
  const [notice, setNotice] = useState('')
  const [myRating, setMyRating] = useState(0)
  const video = useRef(null)
  const { src, status, peerRunning, retryToken, retry } = usePeerStream(media?.videoId)

  useEffect(() => {
    let active = true
    Promise.all([getMediaItem(id), getMyRatings()]).then(([item, ratings]) => {
      if (!active) return
      setMedia(item)
      const existing = ratings.find(x => x.mediaId === item.id)
      if (existing) setMyRating(existing.rating)
    }).catch(() => setNotice('The catalog item could not be loaded.'))
    return () => { active = false }
  }, [id])

  const percent = status && status.totalChunks > 0 ? Math.round((status.downloadedChunks / status.totalChunks) * 100) : 0
  const saveProgress = () => {
    if (!media || !video.current || !Number.isFinite(video.current.currentTime)) return
    const old = readProgress()
    old[media.id] = { id: media.id, videoId: media.videoId, title: media.title, movieLensItemId: media.movieLensItemId, currentTime: video.current.currentTime, duration: video.current.duration || 0, updatedAt: Date.now() }
    localStorage.setItem(progressKey, JSON.stringify(old))
  }
  const resumeProgress = () => {
    const saved = readProgress()[media?.id]
    if (saved?.currentTime > 0 && video.current && (!saved.duration || saved.currentTime < saved.duration - 3))
      video.current.currentTime = saved.currentTime
  }
  const rate = async (value) => {
    if (!media) return
    try {
      await saveRating(media.movieLensItemId ? { movieLensItemId: media.movieLensItemId, rating: value } : { mediaId: media.id, rating: value })
      setMyRating(value)
      setNotice('Rating saved. Your recommendations will update on your next visit.')
    } catch { setNotice('Could not save your rating. Check the tracker connection.') }
  }

  if (!media) return <main className="page"><Navbar><Link to="/browse" className="btn btn-sm">Back</Link></Navbar><p className="player-message">{notice || 'Loading title…'}</p><Footer /></main>

  return (
    <main className="player-page">
      <Navbar><Link to="/browse" className="btn btn-sm">← Browse</Link></Navbar>
      <div className="player-layout">
        <div className="player-main">
          <div className="player-title"><p className="eyebrow">NOW PLAYING</p><h1>{media.title}</h1><p>{media.year || ''} {media.genres?.length ? `· ${media.genres.join(' · ')}` : ''}</p></div>
          {media.videoId ? <>
            <video key={retryToken} ref={video} className="player" src={src} controls autoPlay preload="auto" onLoadedMetadata={resumeProgress} onTimeUpdate={saveProgress} onPause={saveProgress} onEnded={saveProgress} />
            {peerRunning === false && <div className="peer-error" role="alert"><strong>Local Peer app is not running.</strong><span>Start the Peer worker on this computer to stream over the P2P network.</span><button className="btn btn-sm" onClick={retry}>Retry connection</button></div>}
            {peerRunning && !status && <div className="peer-error peer-online">Peer app is online, but this video has not appeared in its local stream status yet.<button className="btn btn-sm" onClick={retry}>Retry status</button></div>}
          </> : <div className="no-video-player"><span>◉</span><h2>Demo: no video available</h2><p>This MovieLens title is catalog metadata used by the recommender.</p></div>}
          <div className="player-rating"><div><span className="eyebrow">YOUR RATING</span><div className="rating-stars">{[1, 2, 3, 4, 5].map(n => <button key={n} className={n <= myRating ? 'active' : ''} onClick={() => rate(n)} aria-label={`Rate ${n} stars`}>★</button>)}</div></div><span className="rating-message">{notice}</span></div>
        </div>
        <aside className="stream-panel"><div className="stream-panel-heading"><span className="live-dot" /> STREAM STATS</div>
          {status ? <><div className="stream-progress"><div className="stream-progress-label"><span>Chunks buffered</span><b>{percent}%</b></div><div className="stream-status-bar"><div className="stream-status-fill" style={{ width: `${percent}%` }} /></div><small>{status.downloadedChunks} / {status.totalChunks} chunks</small></div>
            <dl className="stream-stats"><div><dt>Peers</dt><dd>{status.activePeers}</dd></div><div><dt>SHA-256 mismatches</dt><dd>{status.hashMismatches}</dd></div><div><dt>Bloom false positives</dt><dd>{status.falsePositives}</dd></div></dl>
            <p className="verified-note">Chunks are checked against the manifest before playback.</p></> : <p className="stream-wait">Waiting for the local Peer app to report stream status…</p>}
        </aside>
      </div>
      <Footer />
    </main>
  )
}
