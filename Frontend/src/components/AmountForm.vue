<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'
import Card from 'primevue/card'
import InputNumber from 'primevue/inputnumber'
import Message from 'primevue/message'
import Select from 'primevue/select'
import { deposit, withdraw, type Account } from '../api'

const props = defineProps<{ kind: 'deposit' | 'withdraw'; accounts: Account[] }>()
const emit = defineEmits<{ done: [] }>()

const title = props.kind === 'deposit' ? 'Deposit' : 'Withdraw'
const accountId = ref(props.accounts[0]?.id ?? 1)
const amount = ref<number | null>(null)
const error = ref('')
const busy = ref(false)

async function submit() {
  error.value = ''
  busy.value = true // also blocks a double-click from sending the same operation twice
  try {
    const operation = props.kind === 'deposit' ? deposit : withdraw
    // An empty field is sent as 0 so the API's validation message is shown.
    await operation(accountId.value, amount.value ?? 0)
    amount.value = null
    emit('done')
  } catch (e) {
    error.value = (e as Error).message
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Card>
    <template #title>{{ title }}</template>
    <template #content>
      <form class="form" @submit.prevent="submit">
        <Select v-model="accountId" :options="accounts" option-label="name" option-value="id" aria-label="Account" fluid />
        <!-- Client limits are a convenience only; the API validates every amount. -->
        <InputNumber v-model="amount" mode="currency" currency="USD" locale="en-US" :min="0.01" :max="10000"
          placeholder="Amount" aria-label="Amount" fluid />
        <Button type="submit" :label="title" :loading="busy" />
        <Message v-if="error" severity="error">{{ error }}</Message>
      </form>
    </template>
  </Card>
</template>
