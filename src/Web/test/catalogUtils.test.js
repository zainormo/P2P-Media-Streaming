import test from 'node:test'
import assert from 'node:assert/strict'
import { continueWatching, countRatedTitles, filterCatalog, posterCard, recommendationPreferences } from '../src/features/browse/catalogUtils.js'

test('recommender cards map to catalog shaped MovieLens cards', () => {
  assert.deepEqual(posterCard({ item_id: 7, title: 'Film', genres: ['Drama'], year: 1997, poster_url: '/poster', avg_rating: 4.1 }), {
    id: 'ml-7', title: 'Film', year: 1997, genres: ['Drama'], posterUrl: '/poster', ratingAvg: 4.1, movieLensItemId: 7, videoId: null,
  })
})

test('live search matches title and genre', () => {
  const catalog = [{ id: 'a', title: 'Sintel', genres: ['Fantasy'] }, { id: 'b', title: 'Toy Story', genres: ['Comedy'] }]
  assert.deepEqual(filterCatalog(catalog, 'sint').map(x => x.id), ['a'])
  assert.deepEqual(filterCatalog(catalog, 'comed').map(x => x.id), ['b'])
  assert.deepEqual(filterCatalog(catalog, ''), [])
})

test('continue watching keeps latest items and computes progress', () => {
  const catalog = [{ id: 'bbb', title: 'Bunny' }, { id: 'sintel', title: 'Sintel' }]
  const cards = continueWatching({ bbb: { id: 'bbb', currentTime: 40, duration: 100, updatedAt: 1 }, sintel: { id: 'sintel', currentTime: 50, duration: 100, updatedAt: 2 } }, catalog)
  assert.deepEqual(cards.map(x => [x.id, x.progressPct]), [['sintel', 50], ['bbb', 40]])
})

test('MovieLens and free video ratings become recommender preferences', () => {
  const rows = recommendationPreferences([
    { movieLensItemId: 1, rating: 5 }, { mediaId: 'bbb', rating: 4 }, { mediaId: 'unknown', rating: 3 },
  ], [{ id: 'bbb', genres: ['Animation', 'Comedy'] }])
  assert.deepEqual(rows, [{ item_id: 1, rating: 5 }, { genres: ['Animation', 'Comedy'], rating: 4 }])
})

test('onboarding counts selected titles', () => {
  assert.equal(countRatedTitles({ 1: 5, 2: 4, 8: 3, 10: 2, 11: 5 }), 5)
})
