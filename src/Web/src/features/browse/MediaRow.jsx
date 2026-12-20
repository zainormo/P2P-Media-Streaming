export default function MediaRow({ title, items = [], loading = false, onSelect, onPlay }) {
  return (
    <section className="media-row" aria-label={title}>
      <div className="row-heading"><h2>{title}</h2>{!loading && <span>{items.length} titles</span>}</div>
      <div className="row-track">
        {loading ? Array.from({ length: 7 }, (_, index) => <div className="poster-skeleton" key={index} />) :
          items.map(item => <article className="poster-card" key={item.id}>
            <button className="poster-hit" onClick={() => item.progressPct ? onPlay?.(item) : onSelect(item)} aria-label={`${item.progressPct ? 'Continue watching' : 'More information about'} ${item.title}`}>
              <div className="poster-art" style={item.posterUrl ? { backgroundImage: `linear-gradient(to top,rgba(0,0,0,.88),transparent 62%),url("${item.posterUrl}")` } : undefined}>
                {!item.posterUrl && <span className="poster-fallback">{item.title}</span>}
                <span className="card-play">▶</span>
              </div>
              <div className="poster-hover"><strong>{item.title}</strong><small>{item.year || '—'} · {item.genres?.slice(0, 2).join(' / ') || 'Demo title'}</small><span>★ {Number(item.ratingAvg || 0).toFixed(1)} · Open for details and rating</span>{item.progressPct > 0 && <div className="continue-bar"><span style={{ width: `${item.progressPct}%` }} /></div>}</div>
            </button>
          </article>)}
      </div>
    </section>
  )
}
