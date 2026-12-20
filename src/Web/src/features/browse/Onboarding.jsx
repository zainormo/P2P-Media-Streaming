import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import Navbar from '../../shared/components/Navbar'
import { getMyRatings, posterCard, recommend, saveRating } from './browseApi'
import { countRatedTitles } from './catalogUtils'

export default function Onboarding() {
  const [movies, setMovies] = useState([])
  const [ratings, setRatings] = useState({})
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const nav = useNavigate()

  useEffect(() => {
    let active = true
    Promise.all([recommend('/popular?n=36'), getMyRatings()]).then(([popular, saved]) => {
      if (!active) return
      setMovies(popular.map(posterCard))
      setRatings(Object.fromEntries(saved.filter(x => x.movieLensItemId).map(x => [x.movieLensItemId, x.rating])))
    }).catch(() => setError('Could not load the movie list. The tracker and recommender need to be running.'))
    return () => { active = false }
  }, [])

  const ratedCount = countRatedTitles(ratings)
  const save = async () => {
    if (ratedCount < 5) return
    setBusy(true)
    setError('')
    try {
      await Promise.all(Object.entries(ratings).map(([movieLensItemId, rating]) =>
        saveRating({ movieLensItemId: Number(movieLensItemId), rating })))
      nav('/browse')
    } catch {
      setError('Could not save your ratings. Please retry.')
    } finally {
      setBusy(false)
    }
  }

  return (
    <main className="page onboarding-page">
      <Navbar><span className="onboarding-step">PROFILE SETUP · {Math.min(5, ratedCount)} / 5</span></Navbar>
      <section className="onboarding-intro">
        <p className="eyebrow">A BETTER WATCHLIST STARTS HERE</p>
        <h1>Rate 5 movies you know</h1>
        <p>Pick a star rating for at least five titles. We’ll use your taste to shape your recommendations.</p>
      </section>
      <section className="onboarding-grid" aria-label="Movies to rate">
        {movies.map(movie => (
          <article className={`rate-card ${ratings[movie.movieLensItemId] ? 'is-rated' : ''}`} key={movie.id}>
            <img src={movie.posterUrl || ''} alt={`Poster for ${movie.title}`} onError={e => { e.currentTarget.style.visibility = 'hidden' }} />
            <div className="rate-card-title"><strong>{movie.title}</strong><span>{movie.year || 'MovieLens title'}</span></div>
            <div className="star-picker" role="group" aria-label={`Rate ${movie.title}`}>
              {[1, 2, 3, 4, 5].map(star => <button key={star} type="button" aria-label={`${star} star${star > 1 ? 's' : ''}`} aria-pressed={ratings[movie.movieLensItemId] === star} onClick={() => setRatings(old => ({ ...old, [movie.movieLensItemId]: star }))}>{star <= (ratings[movie.movieLensItemId] || 0) ? '★' : '☆'}</button>)}
            </div>
          </article>
        ))}
      </section>
      <div className="onboarding-submit">
        {error && <p className="error" role="alert">{error}</p>}
        <span>{Math.max(0, 5 - ratedCount)} more rating{5 - ratedCount === 1 ? '' : 's'} needed</span>
        <button className="btn btn-lg" disabled={busy || ratedCount < 5} onClick={save}>{busy ? 'Saving…' : 'Continue to Stremix'}</button>
      </div>
      <Footer />
    </main>
  )
}

function Footer() {
  return <footer className="site-footer">This product uses the TMDB API but is not endorsed or certified by TMDB.</footer>
}
