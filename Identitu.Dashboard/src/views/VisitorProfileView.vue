<template>
  <div class="profile">
    <RouterLink :to="{ name: 'dashboard' }" class="back-link">← Volver</RouterLink>

    <p v-if="notFound" class="card empty-state">Visitante no encontrado.</p>

    <template v-else-if="profile">
      <section class="card header-card">
        <h1>{{ profile.name }} {{ profile.surname }}</h1>
        <dl class="identity">
          <div><dt>DNI</dt><dd>{{ profile.code }}</dd></div>
          <div><dt>Fecha de nacimiento</dt><dd>{{ profile.dateOfBirth ? fmtDate(profile.dateOfBirth) : '—' }}</dd></div>
          <div><dt>Documento</dt><dd>{{ profile.documentType || '—' }}</dd></div>
          <div><dt>Email</dt><dd>{{ profile.email || '—' }}</dd></div>
          <div><dt>Teléfono</dt><dd>{{ profile.phone || '—' }}</dd></div>
        </dl>
      </section>

      <section class="kpis" aria-label="Resumen">
        <article class="card kpi">
          <span class="kpi-label">Entradas totales</span>
          <span class="kpi-value tabular">{{ profile.totalEntries }}</span>
        </article>
        <article class="card kpi">
          <span class="kpi-label">Salas visitadas</span>
          <span class="kpi-value tabular">{{ profile.bySala.length }}</span>
        </article>
        <article class="card kpi">
          <span class="kpi-label">Primera visita</span>
          <span class="kpi-value">{{ fmtDateTime(profile.firstSeen) }}</span>
        </article>
        <article class="card kpi">
          <span class="kpi-label">Última visita</span>
          <span class="kpi-value">{{ fmtDateTime(profile.lastSeen) }}</span>
        </article>
      </section>

      <section class="card panel">
        <header class="panel-head">
          <h2>Entradas por sala</h2>
        </header>
        <div class="table-wrap">
          <table class="data-table">
            <thead>
              <tr><th>Sala</th><th class="num">Entradas</th></tr>
            </thead>
            <tbody>
              <tr v-for="s in profile.bySala" :key="s.sala">
                <td>{{ s.sala }}</td>
                <td class="num">{{ s.count }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </section>

      <section class="card panel">
        <header class="panel-head">
          <h2>Visitas por mes</h2>
          <span class="panel-note">últimos 12 meses</span>
        </header>
        <MonthlyTrendChart
          :months="activity.months"
          :values="activity.monthlyCounts"
          label="Visitas"
        />
      </section>

      <section class="card panel">
        <header class="panel-head">
          <h2>Franjas horarias</h2>
          <span class="panel-note">día de la semana × hora</span>
        </header>
        <WeekHourHeatmap :cells="activity.heatmap" />
      </section>

      <section class="card panel">
        <header class="panel-head">
          <h2>Historial</h2>
        </header>
        <div class="table-wrap">
          <EntriesTable :items="entries" :loading="busy" />
        </div>
        <div class="pager">
          <button class="btn" @click="prev" :disabled="page <= 1">Anterior</button>
          <span class="page-label">Página {{ page }} / {{ pageCount }}</span>
          <button class="btn" @click="next" :disabled="page * pageSize >= total">Siguiente</button>
        </div>
      </section>
    </template>

    <p v-if="error" class="error-text">{{ error }}</p>
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { api } from '../api/client'
import EntriesTable, { type Entry } from '../components/EntriesTable.vue'
import MonthlyTrendChart from '../components/charts/MonthlyTrendChart.vue'
import WeekHourHeatmap from '../components/charts/WeekHourHeatmap.vue'
import type { HeatCell } from '../components/charts/chartData'

const props = defineProps<{ code: string }>()

interface SalaCount { sala: string; count: number }
interface Profile {
  code: string; name: string; surname: string; documentType: string
  dateOfBirth: string | null; email: string; phone: string
  totalEntries: number; firstSeen: string; lastSeen: string; bySala: SalaCount[]
}

const profile = ref<Profile | null>(null)
const notFound = ref(false)
const entries = ref<Entry[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = 50
const busy = ref(false)
const error = ref('')

interface Activity { months: string[]; monthlyCounts: number[]; heatmap: HeatCell[] }
const activity = ref<Activity>({ months: [], monthlyCounts: [], heatmap: [] })

const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize)))

const fmtDateTime = (iso: string) => new Date(iso).toLocaleString('es-ES')
// 'YYYY-MM-DD' -> 'dd/mm/yyyy' without timezone shifts.
const fmtDate = (iso: string) => {
  const [y, m, d] = iso.split('-')
  return y && m && d ? `${d}/${m}/${y}` : iso
}

async function loadProfile() {
  const res = await api(`/api/stats/visitors/${props.code}`)
  if (res.status === 404) { notFound.value = true; return }
  if (!res.ok) { error.value = 'No se pudo cargar el perfil.'; return }
  profile.value = await res.json()
}

async function loadEntries() {
  const res = await api(`/api/stats/visitors/${props.code}/entries?page=${page.value}&pageSize=${pageSize}`)
  if (!res.ok) { error.value = 'No se pudo cargar el historial.'; return }
  const ePage = await res.json()
  entries.value = ePage.items
  total.value = ePage.total
}

async function loadActivity() {
  const res = await api(`/api/stats/visitors/${props.code}/activity?months=12`)
  // Same reasoning as the dashboard overview: the charts index into these
  // arrays, so a null body must degrade to the empty shape, not reach render.
  activity.value = (res.ok && (await res.json())) || { months: [], monthlyCounts: [], heatmap: [] }
}

async function run(work: () => Promise<void>) {
  busy.value = true
  error.value = ''
  try { await work() } finally { busy.value = false }
}

function next() { page.value++; run(loadEntries) }
function prev() { if (page.value > 1) { page.value--; run(loadEntries) } }

async function load() {
  notFound.value = false
  await run(async () => {
    await loadProfile()
    if (!notFound.value) await Promise.all([loadEntries(), loadActivity()])
  })
}

onMounted(load)
watch(() => props.code, () => { page.value = 1; load() })
</script>

<style scoped>
.profile {
  max-width: 1120px;
  margin: 0 auto;
  padding: var(--space-6) var(--space-6) var(--space-8);
  display: grid;
  gap: var(--space-5);
}

.back-link {
  color: var(--text-muted);
  font-size: 0.85rem;
  text-decoration: none;
  justify-self: start;
}
.back-link:hover { color: var(--accent); }

.header-card { padding: var(--space-5); }
.header-card h1 { font-size: 1.4rem; margin-bottom: var(--space-3); }

.identity {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: var(--space-4);
}
.identity dt {
  font-size: 0.72rem;
  font-weight: 600;
  letter-spacing: 0.07em;
  text-transform: uppercase;
  color: var(--text-muted);
}
.identity dd {
  margin: 0.2rem 0 0;
  color: var(--text);
}

@media (max-width: 760px) {
  .profile { padding: var(--space-5) var(--space-4) var(--space-6); }
}
</style>
