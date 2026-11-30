<script setup lang="ts">
import { ref, watch } from 'vue'
import Column from 'primevue/column'
import DataTable from 'primevue/datatable'
import Message from 'primevue/message'
import Tag from 'primevue/tag'
import { formatMoney, getHistory, type LedgerEntry } from '../api'

// refreshKey changes after every successful operation, which reloads the table.
const props = defineProps<{ accountId: number; refreshKey: number }>()

const entries = ref<LedgerEntry[]>([])
const error = ref('')

const labels: Record<LedgerEntry['type'], string> = {
  Deposit: 'Deposit',
  Withdrawal: 'Withdrawal',
  TransferOut: 'Transfer out',
  TransferIn: 'Transfer in',
}

const severities: Record<LedgerEntry['type'], 'success' | 'danger' | 'warn' | 'info'> = {
  Deposit: 'success',
  Withdrawal: 'danger',
  TransferOut: 'warn',
  TransferIn: 'info',
}

const isOutflow = (entry: LedgerEntry) => entry.type === 'Withdrawal' || entry.type === 'TransferOut'
const signedAmount = (entry: LedgerEntry) => (isOutflow(entry) ? -entry.amount : entry.amount)

async function load() {
  error.value = ''
  try {
    entries.value = await getHistory(props.accountId)
  } catch (e) {
    error.value = (e as Error).message
  }
}

watch(() => [props.accountId, props.refreshKey], load, { immediate: true })
</script>

<template>
  <Message v-if="error" severity="error">{{ error }}</Message>
  <DataTable v-else :value="entries" size="small" data-key="id">
    <template #empty>No transactions yet.</template>
    <Column header="Date">
      <template #body="{ data }">{{ new Date(data.createdAt).toLocaleString() }}</template>
    </Column>
    <Column header="Type">
      <template #body="{ data }"><Tag :value="labels[data.type as LedgerEntry['type']]" :severity="severities[data.type as LedgerEntry['type']]" /></template>
    </Column>
    <Column header="Amount" class="number">
      <template #body="{ data }">
        <span :class="{ outflow: isOutflow(data) }">{{ formatMoney(signedAmount(data)) }}</span>
      </template>
    </Column>
    <Column header="Balance after" class="number">
      <template #body="{ data }">{{ formatMoney(data.balanceAfter) }}</template>
    </Column>
  </DataTable>
</template>

<style scoped>
/* Column passes `class` to both the header and body cells. */
:deep(.number) { text-align: right; font-variant-numeric: tabular-nums; }
:deep(.number .p-datatable-column-header-content) { justify-content: flex-end; }
.outflow { color: var(--p-red-600); }
</style>
