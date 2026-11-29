<script setup lang="ts">
import { ref } from 'vue'
import { deposit, withdraw, type Account } from '../api'

const props = defineProps<{ kind: 'deposit' | 'withdraw'; accounts: Account[] }>()
const emit = defineEmits<{ done: [] }>()

const accountId = ref(props.accounts[0]?.id ?? 1)
const amount = ref<number | ''>('')
const error = ref('')
const busy = ref(false)

async function submit() {
  error.value = ''
  busy.value = true // also blocks a double-click from sending the same operation twice
  try {
    const operation = props.kind === 'deposit' ? deposit : withdraw
    await operation(accountId.value, Number(amount.value))
    amount.value = ''
    emit('done')
  } catch (e) {
    error.value = (e as Error).message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <form @submit.prevent="submit">
    <h2>{{ kind === 'deposit' ? 'Deposit' : 'Withdraw' }}</h2>
    <select v-model.number="accountId" aria-label="Account">
      <option v-for="account in accounts" :key="account.id" :value="account.id">{{ account.name }}</option>
    </select>
    <!-- Browser checks are a convenience only; the API validates every amount. -->
    <input v-model.number="amount" type="number" step="0.01" min="0.01" required placeholder="Amount" aria-label="Amount" />
    <button type="submit" :disabled="busy">{{ kind === 'deposit' ? 'Deposit' : 'Withdraw' }}</button>
    <p v-if="error" class="error" role="alert">{{ error }}</p>
  </form>
</template>
