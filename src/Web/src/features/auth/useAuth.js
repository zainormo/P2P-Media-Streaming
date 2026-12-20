import { useNavigate } from 'react-router-dom'
import { login, register } from './authApi'
import { getMyRatings } from '../browse/browseApi'

export function useAuth() {
  const nav = useNavigate()

  return {
    signIn: async (credentials) => {
      const { token } = await login(credentials)
      localStorage.setItem('token', token)
      try {
        const ratings = await getMyRatings()
        nav(ratings.length < 5 ? '/onboarding' : '/browse')
      } catch {
        nav('/browse')
      }
    },
    signUp: async (data) => {
      await register(data)
      nav('/login')
    },
    signOut: () => {
      localStorage.removeItem('token')
      nav('/')
    }
  }
}
