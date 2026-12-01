import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useState,
  type ReactNode,
} from 'react'
import { useNavigate } from 'react-router-dom'
import type { AuthUser } from '../services/auth/auth.types'
import { login as loginRequest } from '../services/auth/authService'
import {
  AUTH_SESSION_EXPIRED_EVENT,
  clearAccessToken,
  getAccessToken,
  getRestoredUser,
  saveAccessToken,
} from '../services/auth/authSession'
import { getCurrentUser } from '../services/auth/currentUserService'
import { toRoleCode } from '../services/auth/permissions'
import type { CurrentUser, RoleCode } from '../types/employees'

interface AuthContextValue {
  user: AuthUser | null
  isAuthenticated: boolean
  isLoading: boolean
  /**
   * Role of the signed-in account from GET /auth/me (database), or null while loading,
   * when signed out or when /auth/me failed. Never read from the token or storage.
   */
  roleCode: RoleCode | null
  isRoleLoading: boolean
  /** Reloads /auth/me, e.g. after an ADMIN changes their own role. */
  refreshCurrentUser: () => void
  login: (email: string, password: string) => Promise<void>
  logout: () => void
}

interface CurrentUserState {
  /** Session version the result belongs to; results of older sessions are ignored. */
  key: string
  currentUser: CurrentUser | null
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined)

interface AuthProviderProps {
  children: ReactNode
}

export function AuthProvider({ children }: AuthProviderProps) {
  const navigate = useNavigate()
  const [user, updateUser] = useState<AuthUser | null>(() => {
    const accessToken = getAccessToken()
    return accessToken ? getRestoredUser(accessToken) : null
  })
  const [isLoading, setIsLoading] = useState(false)
  const [sessionVersion, setSessionVersion] = useState(0)
  const [currentUserState, setCurrentUserState] = useState<CurrentUserState>({
    key: '',
    currentUser: null,
  })

  useEffect(() => {
    if (getAccessToken() !== null && !user) {
      clearAccessToken()
    }
  }, [user])

  useEffect(() => {
    function handleSessionExpired() {
      clearAccessToken()
      updateUser(null)
      navigate('/login', { replace: true })
    }

    window.addEventListener(AUTH_SESSION_EXPIRED_EVENT, handleSessionExpired)
    return () => {
      window.removeEventListener(
        AUTH_SESSION_EXPIRED_EVENT,
        handleSessionExpired,
      )
    }
  }, [navigate])

  // Loads the role from GET /auth/me for every new session (or explicit refresh). A 401 is
  // turned into a session expiry by the apiClient interceptor; any other failure leaves the
  // role unknown, so role-restricted menus stay hidden and the Backend still decides access.
  const currentUserKey = user ? `${user.email}#${sessionVersion}` : ''
  useEffect(() => {
    if (!currentUserKey) {
      return
    }
    let isCurrent = true
    getCurrentUser().then(
      (currentUser) => {
        if (isCurrent) setCurrentUserState({ key: currentUserKey, currentUser: currentUser ?? null })
      },
      () => {
        if (isCurrent) setCurrentUserState({ key: currentUserKey, currentUser: null })
      },
    )
    return () => {
      isCurrent = false
    }
  }, [currentUserKey])

  const isRoleLoading = currentUserKey !== '' && currentUserState.key !== currentUserKey
  const roleCode =
    currentUserKey !== '' && !isRoleLoading
      ? toRoleCode(currentUserState.currentUser?.roleCode)
      : null

  const refreshCurrentUser = useCallback(() => {
    setSessionVersion((version) => version + 1)
  }, [])

  async function login(email: string, password: string): Promise<void> {
    setIsLoading(true)
    try {
      const response = await loginRequest({ email, password })
      saveAccessToken(response.accessToken)
      updateUser(response.user)
      setSessionVersion((version) => version + 1)
    } finally {
      setIsLoading(false)
    }
  }

  function logout() {
    clearAccessToken()
    updateUser(null)
    navigate('/login', { replace: true })
  }

  return (
    <AuthContext.Provider
      value={{
        user,
        isAuthenticated: user !== null,
        isLoading,
        roleCode,
        isRoleLoading,
        refreshCurrentUser,
        login,
        logout,
      }}
    >
      {children}
    </AuthContext.Provider>
  )
}

// The provider and its context hook intentionally share this module.
// oxlint-disable-next-line react/only-export-components
export function useAuth() {
  const context = useContext(AuthContext)
  if (context === undefined) {
    throw new Error('useAuth must be used within an AuthProvider')
  }

  return context
}
