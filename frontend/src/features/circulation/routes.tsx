import type { RouteObject } from 'react-router-dom'
import { MyLoansPage } from './pages/MyLoansPage'
import { MyIncidentReportsPage } from './pages/MyIncidentReportsPage'
import { AdminLoansPage } from './pages/AdminLoansPage'
import { AdminBorrowPage } from './pages/AdminBorrowPage'
import { AdminReturnPage } from './pages/AdminReturnPage'
import { AdminReservationsPage } from './pages/AdminReservationsPage'
import { AdminRenewalsPage } from './pages/AdminRenewalsPage'
import { AdminEventsPage } from './pages/AdminEventsPage'
import { AdminIncidentReportsPage } from './pages/AdminIncidentReportsPage'
import { EventsPage } from './pages/EventsPage'
import { LibrarianDashboardPage } from './pages/LibrarianDashboardPage'
import { PrivateRoute } from '@/features/identity'

export const circulationRoutes: RouteObject[] = [
  {
    path: '/admin/desk',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <LibrarianDashboardPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/my-loans',
    element: (
      <PrivateRoute allowedRoles={['Reader', 'Librarian', 'Admin']}>
        <MyLoansPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/my-incident-reports',
    element: (
      <PrivateRoute allowedRoles={['Reader', 'Librarian', 'Admin']}>
        <MyIncidentReportsPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/admin/loans',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminLoansPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/admin/loans/borrow',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminBorrowPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/admin/loans/return',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminReturnPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/admin/reservations',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminReservationsPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/events',
    element: <EventsPage />,
  },
  {
    path: '/admin/events',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminEventsPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/admin/renewals',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminRenewalsPage />
      </PrivateRoute>
    ),
  },
  {
    path: '/admin/incident-reports',
    element: (
      <PrivateRoute allowedRoles={['Librarian', 'Admin']}>
        <AdminIncidentReportsPage />
      </PrivateRoute>
    ),
  },
]
