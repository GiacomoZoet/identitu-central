import { defineStore } from 'pinia'
import { ref } from 'vue'

const today = new Date().toISOString().slice(0, 10)
const monthAgo = new Date(Date.now() - 30 * 864e5).toISOString().slice(0, 10)

// Holds the dashboard's date range/sala/search/page selections in a store
// (not component-local state) so they survive navigating to a visitor
// profile and back — DashboardView unmounts/remounts on route change, but
// this store, like Pinia stores generally, lives for the app's lifetime.
export const useDashboardFiltersStore = defineStore('dashboardFilters', () => {
  const from = ref(monthAgo)
  const to = ref(today)
  const sala = ref('')
  const q = ref('')
  const page = ref(1)
  // '' means "todos" — no filter, rather than "match blanks".
  const sex = ref('')
  const nationality = ref('')

  return { from, to, sala, q, page, sex, nationality }
})
