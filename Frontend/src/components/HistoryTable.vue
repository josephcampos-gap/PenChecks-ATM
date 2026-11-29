<script setup lang="ts">
import { ref, watch } from 'vue'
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

const signedAmount = (entry: LedgerEntry) =>
  entry.type === 'Withdrawal' || entry.type === 'TransferOut' ? -entry.amount : entry.amount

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
  <p v-if="error" class="error" role="alert">{{ error }}</p>
  <p v-else-if="entries.length === 0">No transactions yet.</p>
  <table v-else>
    <thead>
      <tr><th>Date</th><th>Type</th><th class="number">Amount</th><th class="number">Balance after</th></tr>
    </thead>
    <tbody>
      <tr v-for="entry in entries" :key="entry.id">
        <td>{{ new Date(entry.createdAt).toLocaleString() }}</td>
        <td>{{ labels[entry.type] }}</td>
        <td class="number">{{ formatMoney(signedAmount(entry)) }}</td>
        <td class="number">{{ formatMoney(entry.balanceAfter) }}</td>
      </tr>
    </tbody>
  </table>
</template>
