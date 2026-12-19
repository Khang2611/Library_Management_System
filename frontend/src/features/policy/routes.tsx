import type { RouteObject } from 'react-router-dom'
import { PrivateRoute } from '@/features/identity/components/PrivateRoute'
import { AdminPolicyPage } from './pages/AdminPolicyPage'
import { LibraryPolicyPage } from './pages/LibraryPolicyPage'

export const policyRoutes: RouteObject[] = [
  {
    path: '/policy',
    element: <LibraryPolicyPage />,
  },
  {
    path: '/admin/policy',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminPolicyPage />
      </PrivateRoute>
    ),
  },
]

