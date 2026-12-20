import { api } from '../../shared/api/client'

export const getMedia = (q = '') => api(`/media${q ? `?q=${encodeURIComponent(q)}` : ''}`)
export const getMediaItem = (id) => api(`/media/${encodeURIComponent(id)}`)
export const getMyRatings = () => api('/ratings/me')
export const saveRating = (rating) => api('/ratings', { method: 'POST', body: rating })

const recommender = import.meta.env.VITE_RECOMMENDER_URL ?? 'http://localhost:8000'
export async function recommend(path, options = {}) {
  const response = await fetch(`${recommender}${path}`, {
    method: options.method || 'GET',
    headers: options.body ? { 'Content-Type': 'application/json' } : undefined,
    body: options.body ? JSON.stringify(options.body) : undefined,
  })
  if (!response.ok) throw new Error(`Recommender returned ${response.status}`)
  return response.json()
}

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
