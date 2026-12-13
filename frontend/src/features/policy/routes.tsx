import type { RouteObject } from 'react-router-dom'
import { PrivateRoute } from '@/features/identity/components/PrivateRoute'
import { AdminPolicyPage } from './pages/AdminPolicyPage'

export const policyRoutes: RouteObject[] = [
  {
    path: '/admin/policy',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminPolicyPage />
      </PrivateRoute>
    ),
  },
]

