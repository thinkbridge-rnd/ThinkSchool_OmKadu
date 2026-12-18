import http from 'k6/http';
import { check } from 'k6';

export const options = {
    vus: 5,
    duration: '30s',
    summaryTrendStats: [
        'avg',
        'min',
        'max',
        'p(50)',
        'p(95)',
        'p(99)'
    ]
};

export default function () {
    const response = http.get(
        'http://localhost:5158/api/quotes/slow-quotes'
    );

    if (response.status !== 200) {
        console.log(`Status: ${response.status}`);
        console.log(`Error: ${response.error}`);
        console.log(`Body: ${response.body}`);
    }
    
    check(response, {
        'status is 200': (r) => r.status === 200
    });
}