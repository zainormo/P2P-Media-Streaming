export const posterCard = (row) => ({
  id: `ml-${row.item_id}`,
  title: row.title,
  year: row.year,
  genres: row.genres ?? [],
  posterUrl: row.poster_url,
  ratingAvg: row.avg_rating ?? 0,
  movieLensItemId: row.item_id,
  videoId: null,
})

export function filterCatalog(items, query, limit = 40) {
  const q = query.trim().toLowerCase()
  if (!q) return []
  return items.filter(movie => movie.title?.toLowerCase().includes(q) || movie.genres?.some(g => g.toLowerCase().includes(q))).slice(0, limit)
}

export function continueWatching(progress, catalog) {
  return Object.values(progress).sort((a, b) => b.updatedAt - a.updatedAt).map(watched => {
    const item = catalog.find(candidate => candidate.id === watched.id)
    return item ? { ...item, progressPct: watched.duration > 0 ? Math.min(99, Math.round(watched.currentTime / watched.duration * 100)) : 0 } : null
  }).filter(Boolean).slice(0, 18)
}

export function recommendationPreferences(ratings, catalog) {
  return ratings.map(rating => {
    if (rating.movieLensItemId) return { item_id: rating.movieLensItemId, rating: rating.rating }
    const title = catalog.find(item => item.id === rating.mediaId)
    return title?.genres?.length ? { genres: title.genres, rating: rating.rating } : null
  }).filter(Boolean)
}

export const countRatedTitles = (ratings) => Object.keys(ratings).length
