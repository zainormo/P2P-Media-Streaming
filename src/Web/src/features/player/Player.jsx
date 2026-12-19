import { Link, useParams } from 'react-router-dom'
import Navbar from '../../shared/components/Navbar'
import { usePeerStream } from './usePeerStream'

export default function Player() {
  const { id } = useParams()
  const { src, status } = usePeerStream(id)

  const percent =
    status && status.totalChunks > 0
      ? Math.round((status.downloadedChunks / status.totalChunks) * 100)
      : 0

  return (
    <main className="page">
      <Navbar>
        <Link to="/browse" className="btn btn-sm">Back</Link>
      </Navbar>
      <video className="player" src={src} controls autoPlay preload="auto" />
      {status && (
        <section className="stream-status">
          <div className="stream-status-bar">
            <div className="stream-status-fill" style={{ width: `${percent}%` }} />
          </div>
          <div className="stream-status-meta">
            <span>Buffered: {status.downloadedChunks} / {status.totalChunks} chunks ({percent}%)</span>
            <span>Peers: {status.activePeers}</span>
            <span>SHA-256 mismatches: {status.hashMismatches}</span>
            <span>Bloom false positives: {status.falsePositives}</span>
          </div>
        </section>
      )}
    </main>
  )
}
