<template>
  <div class="dash">
    <div class="dash-head">
      <div>
        <h1>Actividad</h1>
        <p class="dash-sub">Eventos de acceso en tus Salas, {{ fmtDate(from) }} → {{ fmtDate(to) }}</p>
      </div>
    </div>

    <section class="kpis" aria-label="Resumen">
      <article class="card kpi">
        <span class="kpi-label">Visitantes</span>
        <span class="kpi-value tabular">{{ fmt(statVisitors) }}</span>
        <span class="kpi-foot">únicos en el rango</span>
      </article>
      <article class="card kpi">
        <span class="kpi-label">Entradas</span>
        <span class="kpi-value tabular">{{ fmt(statEntries) }}</span>
        <span class="kpi-foot">eventos totales</span>
      </article>
      <article class="card kpi">
        <span class="kpi-label">Salas</span>
        <span class="kpi-value tabular">{{ fmt(statSalas) }}</span>
        <span class="kpi-foot">salas monitorizadas</span>
      </article>
      <article class="card kpi">
        <span class="kpi-label">Media / visitante</span>
        <span class="kpi-value tabular">{{ statAvg }}</span>
        <span class="kpi-foot">entradas por persona</span>
      </article>
    </section>

    <section class="card toolbar">
      <DateRangePicker v-model:from="from" v-model:to="to" />
      <label class="field">
        <span>Sala</span>
        <select v-model="sala" class="input">
          <option value="">Todas las salas</option>
          <option v-for="s in salas" :key="s" :value="s">{{ s }}</option>
        </select>
      </label>
      <button class="btn btn-primary apply-btn" @click="apply" :disabled="busy">
        {{ busy ? 'Cargando…' : 'Aplicar' }}
      </button>
    </section>

    <p v-if="error" class="error-text">{{ error }}</p>

    <section class="card panel">
      <header class="panel-head">
        <h2>Visitantes</h2>
        <span class="badge tabular">{{ fmt(statVisitors) }}</span>
      </header>
      <VisitorsTable :items="visitors" :loading="busy" />
    </section>

    <section class="card panel">
      <header class="panel-head">
        <h2>Entradas</h2>
        <span class="badge tabular">{{ fmt(total) }}</span>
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
  </div>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { api } from '../api/client'
import DateRangePicker from '../components/DateRangePicker.vue'
import EntriesTable, { type Entry } from '../components/EntriesTable.vue'
import VisitorsTable, { type Visitor } from '../components/VisitorsTable.vue'

const today = new Date().toISOString().slice(0, 10)
const monthAgo = new Date(Date.now() - 30 * 864e5).toISOString().slice(0, 10)
const from = ref(monthAgo)
const to = ref(today)
const sala = ref('')
const page = ref(1)
const pageSize = 50

const salas = ref<string[]>([])
const entries = ref<Entry[]>([])
const visitors = ref<Visitor[]>([])
const total = ref(0)
const busy = ref(false)
const error = ref('')

const statVisitors = computed(() => visitors.value.length)
const statEntries = computed(() => total.value)
const statSalas = computed(() => salas.value.length)
const statAvg = computed(() =>
  visitors.value.length ? (total.value / visitors.value.length).toFixed(1) : '0',
)
const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize)))

const fmt = (n: number) => n.toLocaleString('es-ES')
// 'YYYY-MM-DD' -> 'dd/mm/yyyy' without timezone shifts.
const fmtDate = (iso: string) => {
  const [y, m, d] = iso.split('-')
  return y && m && d ? `${d}/${m}/${y}` : iso
}

function rangeParams() {
  const p = new URLSearchParams({ from: `${from.value}T00:00:00`, to: `${to.value}T23:59:59` })
  if (sala.value) p.set('sala', sala.value)
  return p
}

async function load() {
  busy.value = true
  error.value = ''
  try {
    const ep = rangeParams()
    ep.set('page', String(page.value))
    ep.set('pageSize', String(pageSize))
    const [eRes, vRes] = await Promise.all([
      api(`/api/stats/entries?${ep}`),
      api(`/api/stats/visitors?${rangeParams()}`),
    ])
    if (!eRes.ok || !vRes.ok) { error.value = 'No se pudieron cargar las estadísticas.'; return }
    const ePage = await eRes.json()
    entries.value = ePage.items
    total.value = ePage.total
    visitors.value = await vRes.json()
  } finally {
    busy.value = false
  }
}

async function loadSalas() {
  const res = await api('/api/stats/salas')
  if (res.ok) salas.value = await res.json()
}

function apply() { page.value = 1; load() }
function next() { page.value++; load() }
function prev() { if (page.value > 1) { page.value--; load() } }

onMounted(() => { loadSalas(); load() })
</script>

<style scoped>
.dash {
  max-width: 1120px;
  margin: 0 auto;
  padding: var(--space-6) var(--space-6) var(--space-8);
  display: grid;
  gap: var(--space-5);
}

.dash-head h1 { font-size: 1.7rem; }
.dash-sub {
  margin-top: 0.25rem;
  color: var(--text-muted);
  font-size: 0.9rem;
}

/* KPI tiles */
.kpis {
  display: grid;
  grid-template-columns: repeat(4, 1fr);
  gap: var(--space-4);
}
.kpi {
  display: grid;
  gap: 0.3rem;
  padding: var(--space-4) var(--space-5);
  position: relative;
  overflow: hidden;
}
.kpi::before {
  content: "";
  position: absolute;
  inset: 0 auto 0 0;
  width: 3px;
  background: var(--accent);
  opacity: 0.85;
}
.kpi-label {
  font-size: 0.72rem;
  font-weight: 600;
  letter-spacing: 0.07em;
  text-transform: uppercase;
  color: var(--text-muted);
}
.kpi-value {
  font-family: var(--font-mono);
  font-size: 1.85rem;
  font-weight: 600;
  line-height: 1.1;
  letter-spacing: -0.02em;
}
.kpi-foot { font-size: 0.78rem; color: var(--text-faint); }

/* Toolbar */
.toolbar {
  display: flex;
  gap: var(--space-4);
  align-items: end;
  flex-wrap: wrap;
  padding: var(--space-4) var(--space-5);
}
.apply-btn { margin-left: auto; }

/* Panels */
.panel { overflow: hidden; }
.panel-head {
  display: flex;
  align-items: center;
  gap: var(--space-3);
  padding: var(--space-4) var(--space-5);
  border-bottom: 1px solid var(--border);
}
.panel-head h2 { font-size: 1.05rem; }

@media (max-width: 760px) {
  .kpis { grid-template-columns: repeat(2, 1fr); }
  .dash { padding: var(--space-5) var(--space-4) var(--space-6); }
  .apply-btn { margin-left: 0; width: 100%; }
}
</style>
