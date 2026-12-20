import { Link } from 'react-router-dom'

export default function MediaDetails({ item, inList, onClose, onToggleList, onRate }) {
  if (!item) return null
  return (
    <div className="details-backdrop" role="presentation" onMouseDown={e => { if (e.target === e.currentTarget) onClose() }}>
      <section className="details-modal" role="dialog" aria-modal="true" aria-labelledby="details-title">
        <button className="modal-close" onClick={onClose} aria-label="Close details">×</button>
        <div className="details-banner" style={item.backdropUrl || item.posterUrl ? { backgroundImage: `linear-gradient(0deg,#181818,transparent 80%),url("${item.backdropUrl || item.posterUrl}")` } : undefined}>
          <div><p className="eyebrow">STREMIX ORIGINALS · CURATED FOR YOU</p><h2 id="details-title">{item.title}</h2>
            {item.videoId ? <Link className="btn btn-lg" to={`/watch/${item.id}`} onClick={onClose}>▶ Play</Link> : <span className="availability">Demo: no video available</span>}</div>
        </div>
        <div className="details-copy">
          <div className="details-meta"><b>{item.year || '—'}</b><span>★ {Number(item.ratingAvg || 0).toFixed(1)}</span><span>{item.genres?.join(' · ') || 'Uncategorized'}</span></div>
          <p>{item.description || 'A title from the Stremix catalog.'}</p>
          <div className="details-actions">
            <button className="list-toggle" onClick={() => onToggleList(item)}>{inList ? '✓ In My List' : '+ My List'}</button>
            {item.movieLensItemId && <div className="details-rating"><span>Your rating</span>{[1, 2, 3, 4, 5].map(n => <button key={n} onClick={() => onRate(item, n)} aria-label={`Rate ${n} stars`}>★</button>)}</div>}
          </div>
          <p className="catalog-note">{item.videoId ? 'Streamed by your local Peer app.' : 'MovieLens recommendation metadata.'}</p>
        </div>
      </section>
    </div>
  )
}
