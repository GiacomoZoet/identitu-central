<template>
  <div>
    <div class="table-wrap">
      <table class="data-table">
        <thead>
          <tr>
            <th>DNI</th>
            <th>Nombre</th>
            <th class="num">Entradas</th>
            <th>Primera visita</th>
            <th>Última visita</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="v in pageItems" :key="v.code">
            <td class="muted">{{ v.code }}</td>
            <td>
              <RouterLink :to="{ name: 'visitor-profile', params: { code: v.code } }" class="name-link">
                {{ v.name }} {{ v.surname }}
              </RouterLink>
            </td>
            <td class="num">{{ v.entryCount }}</td>
            <td class="muted">{{ new Date(v.firstSeen).toLocaleString('es-ES') }}</td>
            <td class="muted">{{ new Date(v.lastSeen).toLocaleString('es-ES') }}</td>
          </tr>
          <tr v-if="!items.length">
            <td colspan="5" class="empty-state">
              {{ loading ? 'Cargando visitantes…' : 'No hay visitantes en este rango.' }}
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="pageCount > 1" class="pager">
      <button class="btn" @click="prev" :disabled="page <= 1">Anterior</button>
      <span class="page-label">
        {{ rangeStart.toLocaleString('es-ES') }}–{{ rangeEnd.toLocaleString('es-ES') }}
        de {{ items.length.toLocaleString('es-ES') }}
      </span>
      <button class="btn" @click="next" :disabled="page >= pageCount">Siguiente</button>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue'

export interface Visitor {
  code: string; name: string; surname: string;
  entryCount: number; firstSeen: string; lastSeen: string;
}

const props = defineProps<{ items: Visitor[]; loading?: boolean }>()

const PAGE_SIZE = 100
const page = ref(1)

const pageCount = computed(() => Math.max(1, Math.ceil(props.items.length / PAGE_SIZE)))
const rangeStart = computed(() => props.items.length ? (page.value - 1) * PAGE_SIZE + 1 : 0)
const rangeEnd = computed(() => Math.min(page.value * PAGE_SIZE, props.items.length))
const pageItems = computed(() => props.items.slice((page.value - 1) * PAGE_SIZE, page.value * PAGE_SIZE))

// Reset to first page whenever a new dataset arrives.
watch(() => props.items, () => { page.value = 1 })

function next() { if (page.value < pageCount.value) page.value++ }
function prev() { if (page.value > 1) page.value-- }
</script>
