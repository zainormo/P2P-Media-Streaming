import { useEffect, useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import Navbar from '../../shared/components/Navbar'
import Footer from '../../shared/components/Footer'
import { useAuth } from '../auth/useAuth'
import { getMedia, getMyRatings, posterCard, recommend, saveRating } from './browseApi'
import MediaDetails from './MediaDetails'
import MediaRow from './MediaRow'

const progressKey = 'stremix-progress'
const listKey = 'stremix-my-list'
const readJson = (key, fallback) => { try { return JSON.parse(localStorage.getItem(key) || '') ?? fallback } catch { return fallback } }

export default function Browse() {
  const [items, setItems] = useState([])
  const [rows, setRows] = useState({})
  const [loading, setLoading] = useState(true)
  const [query, setQuery] = useState('')
  const [selected, setSelected] = useState(null)
  const [myList, setMyList] = useState(() => readJson(listKey, []))
  const [progress, setProgress] = useState(() => readJson(progressKey, {}))
  const [notice, setNotice] = useState('')
  const { signOut } = useAuth()
  const nav = useNavigate()

  useEffect(() => {
    let active = true
    async function load() {
      try {
        const [catalog, ratings] = await Promise.all([getMedia(), getMyRatings()])
        if (!active) return
        setItems(catalog)
        const popularRows = await recommend('/popular?n=18').then(rows => rows.map(posterCard)).catch(() => catalog.filter(x => x.videoId || x.posterUrl).slice(0, 18))
        let recommended = popularRows
        const preferences = ratings.map(rating => {
          if (rating.movieLensItemId) return { item_id: rating.movieLensItemId, rating: rating.rating }
          const ratedTitle = catalog.find(item => item.id === rating.mediaId)
          return ratedTitle?.genres?.length ? { genres: ratedTitle.genres, rating: rating.rating } : null
        }).filter(Boolean)
        if (preferences.length) {
          recommended = await recommend('/recommend/from-ratings', {
            method: 'POST', body: { ratings: preferences, n: 18 },
          }).then(result => result.items.map(posterCard)).catch(() => popularRows)
        }
        const genreRows = await Promise.all(['Action', 'Comedy', 'Drama', 'Sci-Fi'].map(async genre => {
          try { return [genre, (await recommend(`/genres/${encodeURIComponent(genre)}/top?n=18`)).map(posterCard)] }
          catch { return [genre, catalog.filter(x => x.genres?.includes(genre)).slice(0, 18)] }
        }))
        const watched = Object.values(readJson(progressKey, {})).sort((a, b) => b.updatedAt - a.updatedAt)
        let because = []
        const watchedMovie = watched[0]
        if (watchedMovie?.movieLensItemId) {
          because = await recommend(`/similar/${watchedMovie.movieLensItemId}?n=18`).then(result => result.map(posterCard)).catch(() => [])
        } else if (watchedMovie?.id) {
          const watchedCatalogItem = catalog.find(x => x.id === watchedMovie.id)
          const genre = watchedCatalogItem?.genres?.[0]
          if (genre) because = await recommend(`/genres/${encodeURIComponent(genre)}/top?n=18`).then(result => result.map(posterCard)).catch(() => [])
        }
        if (active) setRows({ recommended, popular: popularRows, genres: genreRows, because, becauseTitle: watchedMovie ? `Because you watched ${watchedMovie.title}` : 'Because you watched', watched })
      } catch {
        if (active) setNotice('The tracker could not load the catalog. Check that the tracker is running and sign in again.')
      } finally { if (active) setLoading(false) }
    }
    load()
    return () => { active = false }
  }, [])

  const filtered = useMemo(() => {
    const q = query.trim().toLowerCase()
    if (!q) return []
    return items.filter(movie => movie.title?.toLowerCase().includes(q) || movie.genres?.some(g => g.toLowerCase().includes(q))).slice(0, 40)
  }, [items, query])
  const featured = items.find(x => x.videoId) || items[0]
  const continueWatching = (rows.watched || []).map(x => {
    const item = items.find(i => i.id === x.id)
    return item ? { ...item, progressPct: x.duration > 0 ? Math.min(99, Math.round(x.currentTime / x.duration * 100)) : 0 } : null
  }).filter(Boolean).slice(0, 18)
  const listItems = myList.map(id => items.find(i => i.id === id)).filter(Boolean)

  const toggleList = (movie) => {
    const next = myList.includes(movie.id) ? myList.filter(id => id !== movie.id) : [...myList, movie.id]
    setMyList(next)
    localStorage.setItem(listKey, JSON.stringify(next))
  }
  const rate = async (movie, value) => {
    try {
      await saveRating(movie.movieLensItemId ? { movieLensItemId: movie.movieLensItemId, rating: value } : { mediaId: movie.id, rating: value })
      setNotice(`Saved your ${value}-star rating for ${movie.title}.`)
      setSelected(null)
    } catch { setNotice('Could not save that rating. Please check your tracker connection.') }
  }
  const openDetails = (movie) => setSelected(movie)

  return (
    <main className="browse-page">
      <Navbar>
        <div className="browse-tools">
          <label className="search-box"><span aria-hidden="true">⌕</span><input aria-label="Search titles" placeholder="Titles, genres…" value={query} onChange={e => setQuery(e.target.value)} /></label>
          <Link className="nav-link" to="/onboarding">Taste profile</Link>
          <button className="btn btn-sm" onClick={signOut}>Sign Out</button>
        </div>
      </Navbar>
      {notice && <div className="browse-notice" role="status"><span>{notice}</span><button onClick={() => setNotice('')} aria-label="Dismiss message">×</button></div>}
      {query.trim() ? <section className="search-results"><p className="eyebrow">SEARCH RESULTS</p><h1>Results for “{query}”</h1><MediaRow title="Titles" items={filtered} loading={loading} onSelect={openDetails} onRate={movie => setSelected(movie)} /></section> : <>
        {featured && <section className="featured-hero" style={featured.backdropUrl || featured.posterUrl ? { backgroundImage: `linear-gradient(90deg,#0b0d12 0%,rgba(11,13,18,.9) 34%,rgba(11,13,18,.12) 100%),linear-gradient(0deg,#090a0d,transparent 50%),url("${featured.backdropUrl || featured.posterUrl}")` } : undefined}>
          <div className="featured-copy"><p className="eyebrow">STREMIX FEATURED · PEER STREAM READY</p><h1>{featured.title}</h1><p>{featured.description || 'Discover independent favorites, new discoveries, and films shared by the Stremix peer network.'}</p><div className="hero-actions"><Link className="btn btn-lg" to={featured.videoId ? `/watch/${featured.id}` : '#'} onClick={e => { if (!featured.videoId) { e.preventDefault(); setSelected(featured) } }}>▶ Play</Link><button className="info-button" onClick={() => openDetails(featured)}>ⓘ More Info</button></div></div>
          <span className="hero-rating">★ {Number(featured.ratingAvg || 0).toFixed(1)} <span>{featured.year || 'FEATURED'}</span></span>
        </section>}
        <div className="browse-content">
          <MediaRow title="Recommended for you" items={rows.recommended || []} loading={loading} onSelect={openDetails} onRate={openDetails} />
          <MediaRow title="Popular on Stremix" items={rows.popular || []} loading={loading} onSelect={openDetails} onRate={openDetails} />
          {rows.because?.length > 0 && <MediaRow title={rows.becauseTitle} items={rows.because} onSelect={openDetails} onRate={openDetails} />}
          {(rows.genres || []).map(([genre, cards]) => <MediaRow key={genre} title={`${genre} picks`} items={cards} loading={loading} onSelect={openDetails} onRate={openDetails} />)}
          {continueWatching.length > 0 && <MediaRow title="Continue watching" items={continueWatching} onSelect={openDetails} onPlay={item => nav(`/watch/${item.id}`)} />}
          {listItems.length > 0 && <MediaRow title="My List" items={listItems} onSelect={openDetails} onRate={openDetails} />}
        </div>
      </>}
      <Footer />
      <MediaDetails item={selected} inList={selected ? myList.includes(selected.id) : false} onClose={() => setSelected(null)} onToggleList={toggleList} onRate={rate} />
    </main>
  )
}
