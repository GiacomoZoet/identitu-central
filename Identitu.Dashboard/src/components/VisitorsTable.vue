<template>
  <div>
    <div class="table-wrap">
      <table class="data-table">
        <thead>
          <tr>
            <th>Code</th>
            <th>Name</th>
            <th class="num">Entries</th>
            <th>First seen</th>
            <th>Last seen</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="v in pageItems" :key="v.code">
            <td class="muted">{{ v.code }}</td>
            <td>{{ v.name }} {{ v.surname }}</td>
            <td class="num">{{ v.entryCount }}</td>
            <td class="muted">{{ new Date(v.firstSeen).toLocaleString() }}</td>
            <td class="muted">{{ new Date(v.lastSeen).toLocaleString() }}</td>
          </tr>
          <tr v-if="!items.length">
            <td colspan="5" class="empty-state">
              {{ loading ? 'Loading visitors…' : 'No visitors for this range.' }}
            </td>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="pageCount > 1" class="pager">
      <button class="btn" @click="prev" :disabled="page <= 1">Prev</button>
      <span class="page-label">
        {{ rangeStart.toLocaleString() }}–{{ rangeEnd.toLocaleString() }}
        of {{ items.length.toLocaleString() }}
      </span>
      <button class="btn" @click="next" :disabled="page >= pageCount">Next</button>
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
